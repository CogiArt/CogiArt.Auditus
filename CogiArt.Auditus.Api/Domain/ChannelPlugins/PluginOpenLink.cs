// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Services;

namespace CogiArt.Auditus.Api.Domain.ChannelPlugins;

/// <summary>
/// The rules of a manifest's <c>openLink</c>: https only, the host is a fixed public host or exactly <c>{key}</c> of the host field,
/// and the rest of the address may hold only the placeholders <c>{id}</c> and <c>{conversation}</c>, whose values the host
/// percent-encodes when it builds a link.
/// </summary>
public static class PluginOpenLink
{
    public const string IdPlaceholder = "{id}";
    public const string ConversationPlaceholder = "{conversation}";

    private const string HttpsPrefix = "https://";
    private const string ProbeValue = "x";
    private static readonly char[] HostEnd = ['/', '?', '#'];

    /// <summary>
    /// True when the template is an acceptable open link for a manifest with this host field.
    /// </summary>
    /// <param name="template">The template</param>
    /// <param name="hostField">The manifest's host field, or null</param>
    public static bool IsValid(string template, PluginField? hostField)
    {
        if (template.Length > ChannelPluginLimits.MaxUrlChars || Split(template) is not { } parts)
        {
            return false;
        }

        var hostIsField = hostField is not null && parts.Host == Placeholder(hostField.Key);
        if (!hostIsField && NetworkHostRule.Normalize(parts.Host) != parts.Host)
        {
            return false;
        }

        var tail = parts.Tail.Replace(IdPlaceholder, ProbeValue, StringComparison.Ordinal)
            .Replace(ConversationPlaceholder, ProbeValue, StringComparison.Ordinal);
        return tail.IndexOfAny([PluginManifestRules.PlaceholderStart, PluginManifestRules.PlaceholderEnd]) < 0
            && !tail.Any(character => char.IsControl(character) || char.IsWhiteSpace(character))
            && Uri.TryCreate(HttpsPrefix + ProbeValue + Dot + ProbeValue + tail, UriKind.Absolute, out _);
    }

    /// <summary>
    /// The fixed host of a valid template, or null when its host is the host field.
    /// </summary>
    /// <param name="template">A validated template</param>
    public static string? FixedHostOf(string template) =>
        Split(template) is { } parts && !parts.Host.StartsWith(PluginManifestRules.PlaceholderStart) ? parts.Host : null;

    /// <summary>
    /// The link to one message, or null when the template needs an account host that is missing.
    /// </summary>
    /// <param name="template">A validated template</param>
    /// <param name="hostField">The manifest's host field, or null</param>
    /// <param name="accountHost">The account's normalised host, or null</param>
    /// <param name="id">The message id</param>
    /// <param name="conversation">The conversation id, or null</param>
    public static string? Build(string template, PluginField? hostField, string? accountHost, string id, string? conversation)
    {
        if (Split(template) is not { } parts)
        {
            return null;
        }

        var host = parts.Host;
        if (hostField is not null && host == Placeholder(hostField.Key))
        {
            if (NetworkHostRule.Normalize(accountHost) is not { } normalized)
            {
                return null;
            }

            host = normalized;
        }

        var tail = parts.Tail.Replace(IdPlaceholder, Uri.EscapeDataString(id), StringComparison.Ordinal)
            .Replace(ConversationPlaceholder, Uri.EscapeDataString(conversation ?? string.Empty), StringComparison.Ordinal);
        return HttpsPrefix + host + tail;
    }

    private const string Dot = ".";

    private static string Placeholder(string key) => PluginManifestRules.PlaceholderStart + key + PluginManifestRules.PlaceholderEnd;

    private static (string Host, string Tail)? Split(string template)
    {
        if (!template.StartsWith(HttpsPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        var rest = template[HttpsPrefix.Length..];
        var end = rest.IndexOfAny(HostEnd);
        return end < 0 ? (rest, string.Empty) : (rest[..end], rest[end..]);
    }
}
