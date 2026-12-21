// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Services;

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>
/// Checks the field values of a channel plugin account against the manifest's fields: a key the manifest does not name, a missing or
/// empty required value, a value over the field's length (<see cref="ChannelPluginLimits.MaxFieldValueChars"/> by default), a value
/// with a control character and a host the <see cref="NetworkHostRule"/> refuses are refused with the key to blame (an unknown key
/// without one). Values are trimmed; an empty optional value is left out. With <c>secretsOnly</c> only the secret fields may be given
/// (a secret replacement), and the stored settings are kept by the caller. The non-secret settings must fit
/// <see cref="ChannelPluginColumnLimits.SettingsLength"/> as JSON.
/// </summary>
public static class PluginAccountValuesRule
{
    /// <param name="fields">The manifest's fields</param>
    /// <param name="values">The given values by key</param>
    /// <param name="secretsOnly">True when only the secret fields are replaced</param>
    public static PluginAccountValues Check(IReadOnlyList<PluginField> fields, IReadOnlyDictionary<string, string> values, bool secretsOnly)
    {
        var byKey = fields.ToDictionary(field => field.Key, StringComparer.Ordinal);
        foreach (var key in values.Keys)
        {
            if (!byKey.TryGetValue(key, out var field) || (secretsOnly && field.Type != PluginFieldType.Secret))
            {
                return PluginAccountValues.Refused(null);
            }
        }

        var settings = new Dictionary<string, string>(StringComparer.Ordinal);
        var secrets = new Dictionary<string, string>(StringComparer.Ordinal);
        var host = string.Empty;
        foreach (var field in fields.Where(field => !secretsOnly || field.Type == PluginFieldType.Secret))
        {
            var value = values.GetValueOrDefault(field.Key)?.Trim() ?? string.Empty;
            if (value.Length == 0)
            {
                if (field.Required)
                {
                    return PluginAccountValues.Refused(field.Key);
                }

                continue;
            }

            if (value.Length > (field.MaxLength ?? ChannelPluginLimits.MaxFieldValueChars) || value.Any(char.IsControl))
            {
                return PluginAccountValues.Refused(field.Key);
            }

            switch (field.Type)
            {
                case PluginFieldType.Secret:
                    secrets[field.Key] = value;
                    break;
                case PluginFieldType.Host when NetworkHostRule.Normalize(value) is { } normalized:
                    host = normalized;
                    settings[field.Key] = normalized;
                    break;
                case PluginFieldType.Host:
                    return PluginAccountValues.Refused(field.Key);
                default:
                    settings[field.Key] = value;
                    break;
            }
        }

        return PluginFieldValues.Write(settings).Length > ChannelPluginColumnLimits.SettingsLength
            ? PluginAccountValues.Refused(null)
            : new PluginAccountValues(settings, secrets, host, false, null);
    }
}
