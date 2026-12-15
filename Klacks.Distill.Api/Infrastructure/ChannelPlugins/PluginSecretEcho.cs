// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Domain.ChannelPlugins;

namespace Klacks.Distill.Api.Infrastructure.ChannelPlugins;

/// <summary>
/// Recognises an answer that repeats a secret of the run, so the script never receives it: every secret value and the Basic value of
/// every basic auth rule of the manifest are looked for in the raw answer and in every decoded string value and property name of
/// the parsed JSON (so JSON escapes such as <c>A</c> or <c>\/</c> do not hide it), each also after percent-decoding, and with
/// any prefix in front (the search is "contains"). Secrets are at least <see cref="PluginSecretRules.MinSecretChars"/> characters
/// (checked before every run). Limit: a secret repeated in fragments or transformed in any other way (split, reversed, re-encoded,
/// hashed) cannot be recognised. A class without a string form, so the secrets cannot be printed.
/// </summary>
internal sealed class PluginSecretEcho
{
    private const char UserSeparator = ':';
    private const char PercentSign = '%';

    private readonly string[] _forms;

    private PluginSecretEcho(string[] forms) => _forms = forms;

    internal static PluginSecretEcho Of(PluginManifest manifest, IReadOnlyDictionary<string, string> settings, PluginSecretValues secrets)
    {
        var basic = manifest.Auth.Values
            .Where(auth => auth.Type == PluginAuthType.Basic && auth.UserField is not null)
            .Select(auth => (User: settings.GetValueOrDefault(auth.UserField!), Secret: secrets.ValueOf(auth.SecretField)))
            .Where(pair => !string.IsNullOrEmpty(pair.User) && !string.IsNullOrEmpty(pair.Secret))
            .Select(pair => Convert.ToBase64String(Encoding.UTF8.GetBytes(pair.User + UserSeparator + pair.Secret)));
        return new PluginSecretEcho(secrets.Values.Where(secret => secret.Length > 0).Concat(basic).Distinct(StringComparer.Ordinal).ToArray());
    }

    /// <summary>
    /// True when the raw text or, when it is JSON, any decoded string value or property name holds a secret form.
    /// </summary>
    /// <param name="text">The raw answer</param>
    /// <param name="document">The parsed answer, or null when it is no JSON</param>
    internal bool IsIn(string text, JsonDocument? document) =>
        Holds(text) || (document is not null && HoldsIn(document.RootElement));

    private bool HoldsIn(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.String:
                return Holds(element.GetString()!);
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    if (HoldsIn(item))
                    {
                        return true;
                    }
                }

                return false;
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    if (Holds(property.Name) || HoldsIn(property.Value))
                    {
                        return true;
                    }
                }

                return false;
            default:
                return false;
        }
    }

    private bool Holds(string text)
    {
        if (_forms.Any(form => text.Contains(form, StringComparison.Ordinal)))
        {
            return true;
        }

        if (!text.Contains(PercentSign, StringComparison.Ordinal))
        {
            return false;
        }

        var decoded = Uri.UnescapeDataString(text);
        return _forms.Any(form => decoded.Contains(form, StringComparison.Ordinal));
    }
}
