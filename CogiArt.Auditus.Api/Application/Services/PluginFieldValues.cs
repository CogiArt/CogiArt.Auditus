// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>
/// The stored form of a channel plugin account's field values: one flat JSON object of string values by field key, used for the
/// non-secret fields (<c>plugin_settings</c>) and, encrypted, for the secret fields (<c>protected_secret</c>). Reading gives null for
/// anything that is not such an object, so a tampered or broken row is never handed to a plugin.
/// </summary>
public static class PluginFieldValues
{
    /// <param name="values">The values by field key</param>
    public static string Write(IReadOnlyDictionary<string, string> values) => JsonSerializer.Serialize(values);

    /// <param name="json">The stored JSON, or null</param>
    public static Dictionary<string, string>? Read(string? json)
    {
        if (string.IsNullOrEmpty(json))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (property.Value.ValueKind != JsonValueKind.String || !values.TryAdd(property.Name, property.Value.GetString()!))
                {
                    return null;
                }
            }

            return values;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
