// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Headers;
using System.Net.Mime;
using System.Text;
using System.Text.Json.Nodes;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;
using CogiArt.Auditus.Api.Domain.Services;

namespace CogiArt.Auditus.PluginKit.Cli.Replay;

/// <summary>
/// The replaceable transport of a replay: the plugin's real requests (built and guarded by the server's own client) reach this handler
/// instead of the network. It builds the request each recorded call stands for from the manifest (host, path, query, body), matches
/// the real request against the next call (or any unused call for a keyed recording) and answers with the recorded status and JSON.
/// A request that matches nothing is noted as a failure and ends the run as unavailable, because the handler throws.
/// </summary>
public sealed class ReplayTransport : HttpMessageHandler
{
    private const string MatchSeparator = "\n";
    private const char QuerySeparator = '&';
    private const char QueryAssign = '=';

    private readonly Recording _recording;
    private readonly IReadOnlyList<string?> _expectedKeys;
    private readonly HashSet<string> _credentialBodyKeys;
    private readonly bool[] _used;
    private readonly List<string> _failures = [];
    private readonly List<int> _served = [];
    private readonly object _gate = new();
    private int _next;

    /// <param name="manifest">The manifest of the plugin under test</param>
    /// <param name="recording">The recording to play</param>
    public ReplayTransport(PluginManifest manifest, Recording recording)
    {
        _recording = recording;
        _used = new bool[recording.Calls.Count];
        _credentialBodyKeys = manifest.Auth.Values.Where(auth => auth.Type == PluginAuthType.Body).Select(auth => auth.BodyKey!).ToHashSet(StringComparer.Ordinal);
        _expectedKeys = recording.Calls.Select(call => ExpectedKey(manifest, recording, call)).ToList();
    }

    public IReadOnlyList<string> Failures
    {
        get
        {
            lock (_gate)
            {
                return _failures.ToList();
            }
        }
    }

    public bool Mismatched => Failures.Count > 0;

    public bool ServedUnauthorized
    {
        get
        {
            lock (_gate)
            {
                return _served.Contains((int)HttpStatusCode.Unauthorized);
            }
        }
    }

    /// <summary>
    /// The numbers (from 1) and routes of the recorded calls that were never made.
    /// </summary>
    public IReadOnlyList<(int Number, string Route)> UnusedCalls
    {
        get
        {
            lock (_gate)
            {
                return _recording.Calls.Select((call, index) => (index + 1, call.Route)).Where(pair => !_used[pair.Item1 - 1]).ToList();
            }
        }
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var key = ActualKey(request);
            var index = _recording.KeyedOrder
                ? Enumerable.Range(0, _used.Length).FirstOrDefault(candidate => !_used[candidate] && _expectedKeys[candidate] == key, -1)
                : (_next < _used.Length && _expectedKeys[_next] == key ? _next : -1);
            if (index < 0)
            {
                _failures.Add(Mismatch(request, key));
                throw new HttpRequestException("The request is not in the recording.");
            }

            _used[index] = true;
            _next++;
            var call = _recording.Calls[index];
            _served.Add(call.Status);
            return Task.FromResult(Answer(call));
        }
    }

    private string Mismatch(HttpRequestMessage request, string actualKey)
    {
        var place = _recording.KeyedOrder ? "in the recording" : $"at this position (call {_next + 1})";
        var expected = !_recording.KeyedOrder && _next < _expectedKeys.Count
            ? $" The recording expects call {_next + 1}: route {_recording.Calls[_next].Route}, {Describe(_expectedKeys[_next])}."
            : string.Empty;
        return $"The plugin made a call that is not {place}: {Describe(actualKey)}.{expected}";
    }

    private static string Describe(string? key)
    {
        if (key is null)
        {
            return "a route the manifest does not declare";
        }

        var parts = key.Split(MatchSeparator);
        var text = $"{parts[0]} https://{parts[1]}{parts[2]}" + (parts[3].Length > 0 ? "?" + parts[3] : string.Empty);
        return parts[4].Length > 0 ? text + " with the body " + parts[4] : text;
    }

    private static HttpResponseMessage Answer(RecordedCall call)
    {
        var content = new ByteArrayContent(call.Json is null ? [] : Encoding.UTF8.GetBytes(RecordingReader.Text(call.Json)));
        content.Headers.ContentType = new MediaTypeHeaderValue(MediaTypeNames.Application.Json);
        return new HttpResponseMessage((HttpStatusCode)call.Status) { Content = content };
    }

    private string ActualKey(HttpRequestMessage request)
    {
        var uri = request.RequestUri!;
        var query = QueryText(uri.Query.TrimStart('?').Split(QuerySeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(part => part.Split(QueryAssign, 2))
            .Select(pair => KeyValuePair.Create(Uri.UnescapeDataString(pair[0]), pair.Length > 1 ? Uri.UnescapeDataString(pair[1]) : string.Empty)));
        string? body = null;
        if (request.Content is not null)
        {
            var parsed = JsonNode.Parse(request.Content.ReadAsStringAsync().GetAwaiter().GetResult()) as JsonObject;
            if (parsed is not null)
            {
                foreach (var credentialKey in _credentialBodyKeys)
                {
                    parsed.Remove(credentialKey);
                }
            }

            body = Canonical(parsed);
        }

        return string.Join(MatchSeparator, request.Method.Method, uri.Host, uri.AbsolutePath, query, body ?? string.Empty);
    }

    private static string? ExpectedKey(PluginManifest manifest, Recording recording, RecordedCall call)
    {
        var route = manifest.Routes.FirstOrDefault(candidate => candidate.Name == call.Route);
        if (route is null)
        {
            return null;
        }

        var host = route.UsesHostField
            ? NetworkHostRule.Normalize(recording.Settings.GetValueOrDefault(manifest.HostField!.Key)) ?? string.Empty
            : route.Host;
        var segments = route.Path[1..].Split('/').Select(segment =>
            PluginManifestRules.PlaceholderOf(segment) is { } placeholder
                ? call.Path.GetValueOrDefault(placeholder.Name, string.Empty) + placeholder.Suffix
                : segment);
        var method = route.Method == PluginRouteMethod.Post ? HttpMethod.Post.Method : HttpMethod.Get.Method;
        var body = route.Method == PluginRouteMethod.Post ? Canonical(call.Body ?? new JsonObject()) : string.Empty;
        return string.Join(MatchSeparator, method, host, "/" + string.Join('/', segments), QueryText(call.Query), body);
    }

    private static string QueryText(IEnumerable<KeyValuePair<string, string>> pairs) =>
        string.Join(QuerySeparator, pairs.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => pair.Key + QueryAssign + pair.Value));

    private static string Canonical(JsonNode? node) => node switch
    {
        JsonObject values => "{" + string.Join(",", values.OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => RecordingReader.Text(JsonValue.Create(pair.Key)!) + ":" + Canonical(pair.Value))) + "}",
        JsonArray items => "[" + string.Join(",", items.Select(Canonical)) + "]",
        null => "null",
        _ => RecordingReader.Text(node),
    };
}
