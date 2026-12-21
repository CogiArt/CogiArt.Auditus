// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Auditus.Api.Domain.Services;

namespace CogiArt.Auditus.Api.Domain.ChannelPlugins;

/// <summary>
/// Reads and validates <c>manifest.json</c> (design section 2): strict JSON without unknown properties, format 1, type <c>channel</c>
/// (<c>language</c> is reserved and refused with its own reason), id, version, plain texts within their caps, at most
/// <see cref="ChannelPluginLimits.MaxFields"/> fields with at most one host field, at most <see cref="ChannelPluginLimits.MaxRoutes"/>
/// routes on a fixed public host or the host field, auth rules that use a secret field and never the query or the path, and an https
/// open link. Every failure throws <see cref="PluginPackageRefusedException"/> with a fixed reason.
/// </summary>
internal static class PluginManifestReader
{
    private const string ChannelType = "channel";
    private const string LanguageType = "language";
    private const string GetMethod = "GET";
    private const string PostMethod = "POST";
    private const string NoAuth = "none";
    private const string PathStart = "/";
    private const char PathSeparator = '/';
    private const string HttpsPrefix = "https://";

    private const string FormatProperty = "format";
    private const string TypeProperty = "type";
    private const string IdProperty = "id";
    private const string VersionProperty = "version";
    private const string NameProperty = "name";
    private const string DescriptionProperty = "description";
    private const string AuthorProperty = "author";
    private const string HomepageProperty = "homepage";
    private const string LicenceProperty = "licence";
    private const string MinApiProperty = "minAuditusApi";
    private const string FieldsProperty = "fields";
    private const string RoutesProperty = "routes";
    private const string AuthProperty = "auth";
    private const string OpenLinkProperty = "openLink";
    private const string KeyProperty = "key";
    private const string LabelProperty = "label";
    private const string HelpProperty = "help";
    private const string RequiredProperty = "required";
    private const string MaxLengthProperty = "maxLength";
    private const string MethodProperty = "method";
    private const string HostProperty = "host";
    private const string PathProperty = "path";
    private const string QueryProperty = "query";
    private const string BodyProperty = "body";
    private const string ReasonProperty = "reason";
    private const string SecretProperty = "secret";
    private const string HeaderProperty = "header";
    private const string PrefixProperty = "prefix";
    private const string UserProperty = "user";

    private static readonly string[] TopLevel =
    [
        FormatProperty, TypeProperty, IdProperty, VersionProperty, NameProperty, DescriptionProperty, AuthorProperty, HomepageProperty,
        LicenceProperty, MinApiProperty, FieldsProperty, RoutesProperty, AuthProperty, OpenLinkProperty,
    ];

    private static readonly IReadOnlyDictionary<string, PluginFieldType> FieldTypes = new Dictionary<string, PluginFieldType>(StringComparer.Ordinal)
    {
        ["host"] = PluginFieldType.Host,
        ["text"] = PluginFieldType.Text,
        ["secret"] = PluginFieldType.Secret,
    };

    private static readonly IReadOnlyDictionary<string, PluginAuthType> AuthTypes = new Dictionary<string, PluginAuthType>(StringComparer.Ordinal)
    {
        ["bearer"] = PluginAuthType.Bearer,
        ["header"] = PluginAuthType.Header,
        ["basic"] = PluginAuthType.Basic,
        ["body"] = PluginAuthType.Body,
    };

    private static readonly string[] DeniedHeaders =
    [
        "Host", "Cookie", "Cookie2", "Set-Cookie", "Transfer-Encoding", "Connection", "Keep-Alive", "Upgrade", "TE", "Trailer", "Expect",
        "Via", "Forwarded", "User-Agent", "Accept", "Range", "Origin", "Referer", "Date", "Max-Forwards", "Pragma", "Cache-Control",
        "X-Original-URL", "X-Rewrite-URL",
        "X-HTTP-Method-Override", "X-Method-Override", "X-HTTP-Method",
    ];

    private static readonly string[] DeniedHeaderPrefixes = ["Content-", "Proxy-", "Sec-", "X-Forwarded-", "Accept-", "If-"];

    /// <param name="json">The text of <c>manifest.json</c></param>
    internal static PluginManifest Read(string json)
    {
        using var document = Parse(json, PluginPackageRefusal.ManifestInvalid);
        var root = PluginJson.Object(document.RootElement, PluginPackageRefusal.ManifestInvalid, TopLevel);

        if (PluginJson.OptionalInt(root, FormatProperty, PluginPackageRefusal.FormatUnsupported) != ChannelPluginLimits.SupportedFormat)
        {
            throw new PluginPackageRefusedException(PluginPackageRefusal.FormatUnsupported);
        }

        switch (PluginJson.RequiredString(root, TypeProperty, PluginPackageRefusal.TypeUnknown))
        {
            case ChannelType:
                break;
            case LanguageType:
                throw new PluginPackageRefusedException(PluginPackageRefusal.TypeLanguage);
            default:
                throw new PluginPackageRefusedException(PluginPackageRefusal.TypeUnknown);
        }

        var minApi = PluginJson.OptionalInt(root, MinApiProperty, PluginPackageRefusal.ManifestInvalid) ?? ChannelPluginLimits.CurrentApi;
        if (minApi < 1)
        {
            throw new PluginPackageRefusedException(PluginPackageRefusal.ManifestInvalid);
        }

        if (minApi > ChannelPluginLimits.CurrentApi)
        {
            throw new PluginPackageRefusedException(PluginPackageRefusal.ApiTooNew);
        }

        var id = PluginJson.RequiredString(root, IdProperty, PluginPackageRefusal.InvalidId);
        Require(PluginManifestRules.IsId(id), PluginPackageRefusal.InvalidId);
        var version = PluginJson.RequiredString(root, VersionProperty, PluginPackageRefusal.InvalidVersion);
        Require(PluginManifestRules.IsVersion(version), PluginPackageRefusal.InvalidVersion);

        var name = Text(root, NameProperty, ChannelPluginLimits.MaxNameChars, required: true);
        Require(!PluginManifestRules.IsBuiltInChannelName(name), PluginPackageRefusal.InvalidText);
        var description = Text(root, DescriptionProperty, ChannelPluginLimits.MaxDescriptionChars, required: false);
        var author = Text(root, AuthorProperty, ChannelPluginLimits.MaxAuthorChars, required: false);
        var licence = Text(root, LicenceProperty, ChannelPluginLimits.MaxLicenceChars, required: false);
        var homepage = PluginJson.OptionalString(root, HomepageProperty, PluginPackageRefusal.InvalidText);
        Require(homepage is null || IsHttpsAddress(homepage), PluginPackageRefusal.InvalidText);

        var fields = Fields(root);
        var auth = Auth(root, fields);
        var routes = Routes(root, fields, auth);

        var openLink = PluginJson.OptionalString(root, OpenLinkProperty, PluginPackageRefusal.InvalidOpenLink);
        Require(openLink is null || PluginOpenLink.IsValid(openLink, fields.FirstOrDefault(field => field.Type == PluginFieldType.Host)),
            PluginPackageRefusal.InvalidOpenLink);

        return new PluginManifest(id, version, name, description, author, homepage, licence, minApi, fields, routes, auth, openLink);
    }

    internal static JsonDocument Parse(string json, PluginPackageRefusal refusal)
    {
        try
        {
            return JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = ChannelPluginLimits.MaxJsonDepth });
        }
        catch (JsonException)
        {
            throw new PluginPackageRefusedException(refusal);
        }
    }

    internal static void Require(bool condition, PluginPackageRefusal refusal)
    {
        if (!condition)
        {
            throw new PluginPackageRefusedException(refusal);
        }
    }

    private static string Text(IReadOnlyDictionary<string, JsonElement> properties, string name, int maxChars, bool required)
    {
        var text = PluginJson.OptionalString(properties, name, PluginPackageRefusal.InvalidText);
        Require(PluginManifestRules.IsPlainText(text, maxChars, required), PluginPackageRefusal.InvalidText);
        return text ?? string.Empty;
    }

    private static bool IsHttpsAddress(string value) =>
        value.Length <= ChannelPluginLimits.MaxUrlChars
        && value.StartsWith(HttpsPrefix, StringComparison.Ordinal)
        && Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && uri.UserInfo.Length == 0
        && !value.Any(character => char.IsControl(character) || char.IsWhiteSpace(character));

    private static List<PluginField> Fields(IReadOnlyDictionary<string, JsonElement> root)
    {
        var fields = PluginJson.Array(root, FieldsProperty, ChannelPluginLimits.MaxFields, PluginPackageRefusal.InvalidField)
            .Select(Field)
            .ToList();
        Require(fields.Select(field => field.Key).Distinct(StringComparer.Ordinal).Count() == fields.Count, PluginPackageRefusal.InvalidField);
        Require(fields.Count(field => field.Type == PluginFieldType.Host) <= 1, PluginPackageRefusal.InvalidField);
        return fields;
    }

    private static PluginField Field(JsonElement element)
    {
        var properties = PluginJson.Object(
            element, PluginPackageRefusal.InvalidField, KeyProperty, TypeProperty, LabelProperty, HelpProperty, RequiredProperty, MaxLengthProperty);
        var key = PluginJson.RequiredString(properties, KeyProperty, PluginPackageRefusal.InvalidField);
        Require(PluginManifestRules.IsKey(key), PluginPackageRefusal.InvalidField);
        Require(FieldTypes.TryGetValue(PluginJson.RequiredString(properties, TypeProperty, PluginPackageRefusal.InvalidField), out var type),
            PluginPackageRefusal.InvalidField);
        var label = PluginJson.RequiredString(properties, LabelProperty, PluginPackageRefusal.InvalidField);
        Require(PluginManifestRules.IsPlainText(label, ChannelPluginLimits.MaxLabelChars, required: true), PluginPackageRefusal.InvalidText);
        var help = PluginJson.OptionalString(properties, HelpProperty, PluginPackageRefusal.InvalidField);
        Require(PluginManifestRules.IsPlainText(help, ChannelPluginLimits.MaxHelpChars, required: false), PluginPackageRefusal.InvalidText);
        var maxLength = PluginJson.OptionalInt(properties, MaxLengthProperty, PluginPackageRefusal.InvalidField);
        Require(maxLength is null || (type != PluginFieldType.Host && maxLength is >= 1 and <= ChannelPluginLimits.MaxFieldValueChars),
            PluginPackageRefusal.InvalidField);
        return new PluginField(key, type, label, help, PluginJson.OptionalBool(properties, RequiredProperty, PluginPackageRefusal.InvalidField), maxLength);
    }

    private static Dictionary<string, PluginAuth> Auth(IReadOnlyDictionary<string, JsonElement> root, IReadOnlyList<PluginField> fields)
    {
        var rules = new Dictionary<string, PluginAuth>(StringComparer.Ordinal);
        if (!root.TryGetValue(AuthProperty, out var element))
        {
            return rules;
        }

        var entries = PluginJson.AnyKeys(element, PluginPackageRefusal.InvalidAuth);
        Require(entries.Count <= ChannelPluginLimits.MaxAuthEntries, PluginPackageRefusal.InvalidAuth);
        foreach (var (name, value) in entries)
        {
            Require(PluginManifestRules.IsKey(name), PluginPackageRefusal.InvalidAuth);
            rules[name] = AuthRule(name, value, fields);
        }

        return rules;
    }

    private static PluginAuth AuthRule(string name, JsonElement element, IReadOnlyList<PluginField> fields)
    {
        var properties = PluginJson.Object(
            element, PluginPackageRefusal.InvalidAuth, TypeProperty, SecretProperty, HeaderProperty, PrefixProperty, UserProperty, KeyProperty);
        Require(AuthTypes.TryGetValue(PluginJson.RequiredString(properties, TypeProperty, PluginPackageRefusal.InvalidAuth), out var type),
            PluginPackageRefusal.InvalidAuth);
        var secret = PluginJson.RequiredString(properties, SecretProperty, PluginPackageRefusal.InvalidAuth);
        Require(fields.Any(field => field.Key == secret && field.Type == PluginFieldType.Secret), PluginPackageRefusal.InvalidAuth);

        var header = PluginJson.OptionalString(properties, HeaderProperty, PluginPackageRefusal.InvalidAuth);
        var prefix = PluginJson.OptionalString(properties, PrefixProperty, PluginPackageRefusal.InvalidAuth);
        var user = PluginJson.OptionalString(properties, UserProperty, PluginPackageRefusal.InvalidAuth);
        var bodyKey = PluginJson.OptionalString(properties, KeyProperty, PluginPackageRefusal.InvalidAuth);

        switch (type)
        {
            case PluginAuthType.Bearer:
                Require(header is null && prefix is null && user is null && bodyKey is null, PluginPackageRefusal.InvalidAuth);
                break;
            case PluginAuthType.Header:
                Require(user is null && bodyKey is null && IsAllowedHeader(header), PluginPackageRefusal.InvalidAuth);
                Require(prefix is null || PluginManifestRules.IsHeaderPrefix(prefix), PluginPackageRefusal.InvalidAuth);
                break;
            case PluginAuthType.Basic:
                Require(header is null && prefix is null && bodyKey is null, PluginPackageRefusal.InvalidAuth);
                Require(fields.Any(field => field.Key == user && field.Type == PluginFieldType.Text), PluginPackageRefusal.InvalidAuth);
                break;
            default:
                Require(header is null && prefix is null && user is null && PluginManifestRules.IsBodyKey(bodyKey), PluginPackageRefusal.InvalidAuth);
                break;
        }

        return new PluginAuth(name, type, secret, header, prefix ?? string.Empty, user, bodyKey);
    }

    private static bool IsAllowedHeader(string? header) =>
        PluginManifestRules.IsHeaderName(header)
        && !DeniedHeaders.Contains(header, StringComparer.OrdinalIgnoreCase)
        && !DeniedHeaderPrefixes.Any(prefix => header!.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

    private static List<PluginRoute> Routes(
        IReadOnlyDictionary<string, JsonElement> root, IReadOnlyList<PluginField> fields, IReadOnlyDictionary<string, PluginAuth> auth)
    {
        var routes = PluginJson.Array(root, RoutesProperty, ChannelPluginLimits.MaxRoutes, PluginPackageRefusal.InvalidRoute)
            .Select(element => Route(element, fields, auth))
            .ToList();
        Require(routes.Select(route => route.Name).Distinct(StringComparer.Ordinal).Count() == routes.Count, PluginPackageRefusal.InvalidRoute);
        return routes;
    }

    private static PluginRoute Route(JsonElement element, IReadOnlyList<PluginField> fields, IReadOnlyDictionary<string, PluginAuth> auth)
    {
        var properties = PluginJson.Object(
            element, PluginPackageRefusal.InvalidRoute, NameProperty, MethodProperty, HostProperty, PathProperty, QueryProperty, BodyProperty,
            AuthProperty, ReasonProperty);
        var name = PluginJson.RequiredString(properties, NameProperty, PluginPackageRefusal.InvalidRoute);
        Require(PluginManifestRules.IsRouteName(name), PluginPackageRefusal.InvalidRoute);
        var method = PluginJson.RequiredString(properties, MethodProperty, PluginPackageRefusal.InvalidRoute) switch
        {
            GetMethod => PluginRouteMethod.Get,
            PostMethod => PluginRouteMethod.Post,
            _ => throw new PluginPackageRefusedException(PluginPackageRefusal.InvalidRoute),
        };

        var host = PluginJson.RequiredString(properties, HostProperty, PluginPackageRefusal.InvalidHost);
        var hostField = fields.FirstOrDefault(field => field.Type == PluginFieldType.Host);
        Require(
            (hostField is not null && host == PluginManifestRules.PlaceholderStart + hostField.Key + PluginManifestRules.PlaceholderEnd)
            || NetworkHostRule.Normalize(host) == host,
            PluginPackageRefusal.InvalidHost);

        var path = PluginJson.RequiredString(properties, PathProperty, PluginPackageRefusal.InvalidRoute);
        Require(IsPathTemplate(path), PluginPackageRefusal.InvalidRoute);

        var query = PluginJson.StringArray(
            properties, QueryProperty, ChannelPluginLimits.MaxRouteKeys, PluginManifestRules.IsQueryKey, PluginPackageRefusal.InvalidRoute);
        var body = PluginJson.StringArray(
            properties, BodyProperty, ChannelPluginLimits.MaxRouteKeys, PluginManifestRules.IsBodyKey, PluginPackageRefusal.InvalidRoute);
        var reason = PluginJson.OptionalString(properties, ReasonProperty, PluginPackageRefusal.InvalidRoute);
        if (method == PluginRouteMethod.Get)
        {
            Require(!properties.ContainsKey(BodyProperty) && reason is null, PluginPackageRefusal.InvalidRoute);
        }
        else
        {
            Require(!properties.ContainsKey(QueryProperty), PluginPackageRefusal.InvalidRoute);
            Require(PluginManifestRules.IsPlainText(reason, ChannelPluginLimits.MaxReasonChars, required: true), PluginPackageRefusal.InvalidText);
        }

        var authName = PluginJson.OptionalString(properties, AuthProperty, PluginPackageRefusal.InvalidAuth) ?? NoAuth;
        if (authName == NoAuth)
        {
            return new PluginRoute(name, method, host, path, query, body, null, reason);
        }

        Require(auth.TryGetValue(authName, out var rule), PluginPackageRefusal.InvalidAuth);
        Require(rule!.Type != PluginAuthType.Body || (method == PluginRouteMethod.Post && !body.Contains(rule.BodyKey!, StringComparer.Ordinal)),
            PluginPackageRefusal.InvalidAuth);
        return new PluginRoute(name, method, host, path, query, body, authName, reason);
    }

    private static bool IsPathTemplate(string path)
    {
        if (!path.StartsWith(PathStart, StringComparison.Ordinal) || path.Length > ChannelPluginLimits.MaxPathChars)
        {
            return false;
        }

        var segments = path[PathStart.Length..].Split(PathSeparator);
        if (segments.Length > ChannelPluginLimits.MaxPathSegments)
        {
            return false;
        }

        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var segment in segments)
        {
            if (PluginManifestRules.PlaceholderOf(segment) is { } placeholder)
            {
                if (!names.Add(placeholder.Name))
                {
                    return false;
                }
            }
            else if (!PluginManifestRules.IsLiteralSegment(segment))
            {
                return false;
            }
        }

        return true;
    }
}
