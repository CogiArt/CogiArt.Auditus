// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;

namespace CogiArt.Auditus.Api.Infrastructure.ChannelPlugins;

/// <summary>
/// Recognises an answer that repeats a secret of the run, so the script never receives it: every secret value and the Basic value of
/// every basic auth rule of the manifest are looked for in the raw answer and in every decoded string value and property name of
/// the parsed JSON (so JSON escapes such as <c>A</c> or <c>\/</c> do not hide it), each also after up to three rounds of
/// percent-decoding, without regard to case and with any prefix in front (the search is "contains"); when a secret consists of
/// digits only, every JSON number is also looked at as its plain digits, so an all-digit secret written as <c>1.2345678901e10</c> is found. Secrets are at least <see cref="PluginSecretRules.MinSecretChars"/> characters
/// (checked before every run). Limit: a secret repeated in fragments or transformed in any other way (split, reversed, re-encoded,
/// hashed) cannot be recognised. A class without a string form, so the secrets cannot be printed.
/// </summary>
internal sealed class PluginSecretEcho
{
    private const char UserSeparator = ':';
    private const char PercentSign = '%';
    private const char Zero = '0';
    private const char DecimalPoint = '.';
    private const int MaxPercentRounds = 3;
    private const int MaxExponentZeros = 64;

    private readonly string[] _forms;
    private readonly bool _hasDigitForm;

    private PluginSecretEcho(string[] forms)
    {
        _forms = forms;
        _hasDigitForm = forms.Any(form => form.All(char.IsAsciiDigit));
    }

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
            case JsonValueKind.Number:
                return _hasDigitForm && DigitsOf(element.GetRawText()) is { Length: > 0 } digits && Holds(digits);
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
        for (var round = 0; ; round++)
        {
            if (_forms.Any(form => text.Contains(form, StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }

            if (round == MaxPercentRounds || !text.Contains(PercentSign, StringComparison.Ordinal))
            {
                return false;
            }

            var decoded = Uri.UnescapeDataString(text);
            if (decoded == text)
            {
                return false;
            }

            text = decoded;
        }
    }

    private static string? DigitsOf(string number)
    {
        var exponentAt = number.IndexOfAny(['e', 'E']);
        var exponent = 0;
        if (exponentAt >= 0 && !int.TryParse(number[(exponentAt + 1)..], System.Globalization.NumberStyles.AllowLeadingSign,
                System.Globalization.CultureInfo.InvariantCulture, out exponent))
        {
            return null;
        }

        var mantissa = (exponentAt >= 0 ? number[..exponentAt] : number).TrimStart('-');
        var pointAt = mantissa.IndexOf(DecimalPoint);
        var fractionDigits = pointAt >= 0 ? mantissa.Length - pointAt - 1 : 0;
        var digits = mantissa.Replace(DecimalPoint.ToString(), string.Empty, StringComparison.Ordinal).TrimStart(Zero);
        var zeros = Math.Clamp(exponent - fractionDigits, 0, MaxExponentZeros);
        return digits + new string(Zero, zeros);
    }
}
