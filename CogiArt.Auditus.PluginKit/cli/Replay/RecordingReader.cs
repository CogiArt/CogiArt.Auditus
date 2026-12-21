// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;

namespace CogiArt.Auditus.PluginKit.Cli.Replay;

/// <summary>
/// Reads a recording file. A value of the wrong kind is a <see cref="RecordingInvalidException"/> that names the part. The state of
/// <c>stateJson</c> becomes compact JSON text, as the script gets it from the server.
/// </summary>
public static class RecordingReader
{
    private const int SupportedFormat = 1;
    private const string TimeFormat = "yyyy-MM-dd'T'HH:mm:ss'Z'";

    private static readonly JsonSerializerOptions Compact = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <param name="path">The recording file</param>
    public static Recording Read(string path)
    {
        try
        {
            return Parse(JsonNode.Parse(File.ReadAllText(path)) as JsonObject ?? throw Invalid("the file is not a JSON object"));
        }
        catch (JsonException)
        {
            throw Invalid("the file is not valid JSON");
        }
        catch (Exception exception) when (exception is InvalidOperationException or FormatException or KeyNotFoundException)
        {
            throw Invalid("a value has the wrong kind (" + exception.Message + ")");
        }
    }

    /// <summary>
    /// The JSON of a node as compact text with the same escaping a script sees.
    /// </summary>
    /// <param name="node">The node</param>
    public static string Text(JsonNode node) => node.ToJsonString(Compact);

    private static Recording Parse(JsonObject root)
    {
        if (Int(root, "format") != SupportedFormat)
        {
            throw Invalid("format must be 1");
        }

        var entry = Required(root, "entry") switch
        {
            "check" => RecordingEntry.Check,
            "read" => RecordingEntry.Read,
            "readOne" => RecordingEntry.ReadOne,
            _ => throw Invalid("entry must be check, read or readOne"),
        };
        if (entry == RecordingEntry.ReadOne && Optional(root, "id") is null)
        {
            throw Invalid("a readOne recording needs an id");
        }

        var settings = (root["settings"] as JsonObject ?? throw Invalid("settings is missing"))
            .ToDictionary(pair => pair.Key, pair => pair.Value?.GetValue<string>() ?? string.Empty, StringComparer.Ordinal);
        var account = root["account"] is JsonObject accountNode
            ? new PluginAccountIdentity(Required(accountNode, "userId"), Required(accountNode, "userName"))
            : null;
        var state = root["stateJson"] is { } stateJson ? Text(stateJson) : Optional(root, "state");
        return new Recording(
            Required(root, "description"),
            entry,
            Optional(root, "id"),
            Optional(root, "conversation"),
            settings,
            account,
            state,
            Time(root, "nowUtc"),
            Time(root, "sinceUtc"),
            root["maxMessages"] is { } max ? max.GetValue<int>() : ChannelPluginLimits.MaxMessages,
            Optional(root, "callOrder") == "keyed",
            (root["calls"] as JsonArray ?? throw Invalid("calls is missing")).Select(CallOf).ToList(),
            ExpectationOf(root["expect"] as JsonObject ?? throw Invalid("expect is missing")));
    }

    private static RecordedCall CallOf(JsonNode? node)
    {
        var call = node as JsonObject ?? throw Invalid("a call is not an object");
        var answer = call["answer"] as JsonObject ?? throw Invalid("a call has no answer");
        return new RecordedCall(
            Required(call, "route"), Texts(call["path"]), Texts(call["query"]), call["body"], Int(answer, "status"), answer["json"]);
    }

    private static RecordedExpectation ExpectationOf(JsonObject expect)
    {
        var hasResult = expect.ContainsKey("result");
        var error = Optional(expect, "error");
        if (hasResult == (error is not null))
        {
            throw Invalid("expect needs exactly one of result and error");
        }

        var notes = expect["notes"] is JsonArray array ? array.Select(item => item!.GetValue<string>()).ToList() : null;
        return new RecordedExpectation(expect["result"], error, notes);
    }

    private static Dictionary<string, string> Texts(JsonNode? node) =>
        node is JsonObject values
            ? values.ToDictionary(pair => pair.Key, pair => TextOf(pair.Value), StringComparer.Ordinal)
            : new Dictionary<string, string>(StringComparer.Ordinal);

    private static string TextOf(JsonNode? value) => value switch
    {
        JsonValue text when text.TryGetValue<string>(out var asString) => asString,
        JsonValue other => other.ToJsonString(),
        _ => throw Invalid("a path or query value is not a string, number or boolean"),
    };

    private static DateTime Time(JsonObject node, string name) =>
        DateTime.ParseExact(Required(node, name), TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal);

    private static int Int(JsonObject node, string name) =>
        node[name] is { } value ? value.GetValue<int>() : throw Invalid($"{name} is missing");

    private static string Required(JsonObject node, string name) =>
        Optional(node, name) ?? throw Invalid($"{name} is missing");

    private static string? Optional(JsonObject node, string name) => node[name]?.GetValue<string>();

    private static RecordingInvalidException Invalid(string reason) => new("The recording is not valid: " + reason + ".");
}
