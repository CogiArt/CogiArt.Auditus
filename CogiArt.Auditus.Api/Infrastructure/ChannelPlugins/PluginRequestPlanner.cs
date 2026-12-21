// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Infrastructure.Network;

namespace CogiArt.Auditus.Api.Infrastructure.ChannelPlugins;

/// <summary>
/// Turns one script call into a <see cref="PluginRequestPlan"/> (design D2 to D4): the route must be declared; the host is the fixed
/// host or the account's host field (checked again by <see cref="NetworkHostRule"/>); every path placeholder needs a value of the safe
/// characters (never <c>.</c> or <c>..</c>) and no other path value is allowed; a GET carries only declared query keys with values
/// without control characters, a POST a JSON object of declared keys within <see cref="RequestBodyRule.MaxAllowedBodyBytes"/>. The
/// credential of the route's auth rule is put in by the host: a bearer, a header (prefix and secret), basic (text field and secret) or
/// the body key of a POST; never into the path or the query, and a script may not set the body key itself. The allow-list holds exactly
/// this route on exactly this host. A call that breaks a rule ends the run as failed; a missing or unusable secret as sign-in required.
/// </summary>
internal static class PluginRequestPlanner
{
    private const string BearerScheme = "Bearer";
    private const string BasicScheme = "Basic";
    private const char UserSeparator = ':';
    private const char PathSeparator = '/';
    private const char QueryMark = '?';
    private const char QueryJoin = '&';
    private const char QueryAssign = '=';

    /// <param name="manifest">The plugin's manifest</param>
    /// <param name="settings">The account's non-secret field values</param>
    /// <param name="secrets">The account's secret field values</param>
    /// <param name="call">The script's call</param>
    internal static PluginRequestPlan Plan(
        PluginManifest manifest, IReadOnlyDictionary<string, string> settings, PluginSecretValues secrets, PluginCall call)
    {
        var route = manifest.Routes.FirstOrDefault(candidate => candidate.Name == call.Route) ?? throw Failed();
        var host = HostOf(manifest, route, settings);
        var templateSegments = route.Path[1..].Split(PathSeparator);
        var path = PathOf(templateSegments, call.Path);
        var auth = route.Auth is { } name ? manifest.Auth[name] : null;
        var secret = auth is null ? null : SecretOf(secrets, auth);

        string query;
        byte[]? body = null;
        if (route.Method == PluginRouteMethod.Get)
        {
            Require(call.Body.Count == 0);
            query = QueryOf(route, call.Query);
        }
        else
        {
            Require(call.Query.Count == 0);
            query = string.Empty;
            body = BodyOf(route, call.Body, auth?.Type == PluginAuthType.Body ? auth : null, secret);
        }

        AuthenticationHeaderValue? authorization = null;
        KeyValuePair<string, string>? header = null;
        switch (auth?.Type)
        {
            case PluginAuthType.Bearer:
                authorization = new AuthenticationHeaderValue(BearerScheme, secret);
                break;
            case PluginAuthType.Header:
                header = KeyValuePair.Create(auth.HeaderName!, auth.HeaderPrefix + secret);
                break;
            case PluginAuthType.Basic:
                authorization = new AuthenticationHeaderValue(BasicScheme, BasicValue(settings, auth, secret!));
                break;
        }

        var allowList = AllowListOf(route, templateSegments, host, auth?.Type == PluginAuthType.Body ? auth.BodyKey : null);
        return new PluginRequestPlan(route.Method, host, PathSeparator + path + query, body, authorization, header, allowList);
    }

    private static string HostOf(PluginManifest manifest, PluginRoute route, IReadOnlyDictionary<string, string> settings)
    {
        if (!route.UsesHostField)
        {
            return route.Host;
        }

        return NetworkHostRule.Normalize(settings.GetValueOrDefault(manifest.HostField!.Key)) ?? throw Failed();
    }

    private static string? SecretOf(PluginSecretValues secrets, PluginAuth auth)
    {
        var secret = secrets.ValueOf(auth.SecretField);
        if (string.IsNullOrEmpty(secret) || secret.Any(char.IsControl))
        {
            throw new PluginRunEndedException(PluginRunOutcome.SignInRequired);
        }

        return secret;
    }

    private static string PathOf(string[] templateSegments, IReadOnlyList<KeyValuePair<string, string>> values)
    {
        var given = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (name, value) in values)
        {
            Require(given.TryAdd(name, value) && PluginManifestRules.IsSegmentValue(value));
        }

        var used = 0;
        var segments = templateSegments.Select(segment =>
        {
            if (PluginManifestRules.PlaceholderOf(segment) is not { } placeholder)
            {
                return segment;
            }

            used++;
            return (given.GetValueOrDefault(placeholder.Name) ?? throw Failed()) + placeholder.Suffix;
        }).ToList();
        Require(used == given.Count);
        return string.Join(PathSeparator, segments);
    }

    private static string QueryOf(PluginRoute route, IReadOnlyList<KeyValuePair<string, string>> values)
    {
        if (values.Count == 0)
        {
            return string.Empty;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var parts = values.Select(pair =>
        {
            Require(route.Query.Contains(pair.Key, StringComparer.Ordinal) && seen.Add(pair.Key) && IsQueryValue(pair.Value));
            return Uri.EscapeDataString(pair.Key) + QueryAssign + Uri.EscapeDataString(pair.Value);
        });
        return QueryMark + string.Join(QueryJoin, parts);
    }

    private static byte[] BodyOf(PluginRoute route, IReadOnlyList<KeyValuePair<string, JsonElement>> values, PluginAuth? bodyAuth, string? secret)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            foreach (var (key, value) in values)
            {
                Require(route.Body.Contains(key, StringComparer.Ordinal) && key != bodyAuth?.BodyKey && seen.Add(key));
                writer.WritePropertyName(key);
                value.WriteTo(writer);
            }

            if (bodyAuth is not null)
            {
                writer.WriteString(bodyAuth.BodyKey!, secret);
            }

            writer.WriteEndObject();
        }

        Require(buffer.Length <= RequestBodyRule.MaxAllowedBodyBytes);
        return buffer.ToArray();
    }

    private static string BasicValue(IReadOnlyDictionary<string, string> settings, PluginAuth auth, string secret)
    {
        var user = settings.GetValueOrDefault(auth.UserField!);
        if (string.IsNullOrEmpty(user) || user.Contains(UserSeparator) || user.Any(char.IsControl))
        {
            throw new PluginRunEndedException(PluginRunOutcome.SignInRequired);
        }

        return Convert.ToBase64String(Encoding.UTF8.GetBytes(user + UserSeparator + secret));
    }

    private static ReadOnlyHttpAllowList AllowListOf(PluginRoute route, string[] templateSegments, string host, string? bodyKey)
    {
        var placeholders = new Dictionary<string, Func<string, bool>>(StringComparer.Ordinal);
        foreach (var segment in templateSegments)
        {
            if (PluginManifestRules.PlaceholderOf(segment) is { } placeholder)
            {
                placeholders[PluginManifestRules.PlaceholderStart + placeholder.Name + PluginManifestRules.PlaceholderEnd] =
                    PluginManifestRules.IsSegmentValue;
            }
        }

        var template = string.Join(PathSeparator, templateSegments);
        var none = new HashSet<string>(StringComparer.Ordinal);
        var allowedRoute = route.Method == PluginRouteMethod.Get
            ? new AllowedRoute(
                HttpMethod.Get, template,
                new QueryRule(route.Query.ToDictionary(key => key, _ => (Func<string, bool>)IsQueryValue, StringComparer.Ordinal), none))
            : new AllowedRoute(
                HttpMethod.Post, template,
                Body: new RequestBodyRule(
                    route.Body.Concat(bodyKey is null ? [] : [bodyKey])
                        .ToDictionary(key => key, _ => (Func<JsonElement, bool>)AnyValue, StringComparer.Ordinal),
                    none));
        return new ReadOnlyHttpAllowList(
            [allowedRoute], placeholders, candidate => string.Equals(candidate, host, StringComparison.Ordinal),
            route.Method == PluginRouteMethod.Post ? RequestBodyRule.MaxAllowedBodyBytes : 0);
    }

    private static bool AnyValue(JsonElement value) => true;

    private static bool IsQueryValue(string value) =>
        value.Length <= ChannelPluginHttpConstants.MaxQueryValueChars && !value.Any(char.IsControl);

    private static void Require(bool condition)
    {
        if (!condition)
        {
            throw Failed();
        }
    }

    private static PluginRunEndedException Failed() => new(PluginRunOutcome.Failed);
}
