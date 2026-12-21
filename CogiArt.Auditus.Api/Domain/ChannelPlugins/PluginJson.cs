// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace CogiArt.Auditus.Api.Domain.ChannelPlugins;

/// <summary>
/// Strict readers over a parsed manifest or translation: an object may hold only the named properties, each once; a value of the wrong
/// JSON kind refuses the package with the given reason.
/// </summary>
internal static class PluginJson
{
    internal static IReadOnlyDictionary<string, JsonElement> Object(JsonElement element, PluginPackageRefusal refusal, params string[] allowed)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new PluginPackageRefusedException(refusal);
        }

        var properties = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
        {
            if (!allowed.Contains(property.Name, StringComparer.Ordinal) || !properties.TryAdd(property.Name, property.Value))
            {
                throw new PluginPackageRefusedException(refusal);
            }
        }

        return properties;
    }

    internal static IReadOnlyDictionary<string, JsonElement> AnyKeys(JsonElement element, PluginPackageRefusal refusal)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new PluginPackageRefusedException(refusal);
        }

        var properties = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
        {
            if (!properties.TryAdd(property.Name, property.Value))
            {
                throw new PluginPackageRefusedException(refusal);
            }
        }

        return properties;
    }

    internal static string? OptionalString(IReadOnlyDictionary<string, JsonElement> properties, string name, PluginPackageRefusal refusal)
    {
        if (!properties.TryGetValue(name, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        return value.ValueKind == JsonValueKind.String ? value.GetString() : throw new PluginPackageRefusedException(refusal);
    }

    internal static string RequiredString(IReadOnlyDictionary<string, JsonElement> properties, string name, PluginPackageRefusal refusal) =>
        OptionalString(properties, name, refusal) ?? throw new PluginPackageRefusedException(refusal);

    internal static bool OptionalBool(IReadOnlyDictionary<string, JsonElement> properties, string name, PluginPackageRefusal refusal)
    {
        if (!properties.TryGetValue(name, out var value))
        {
            return false;
        }

        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => throw new PluginPackageRefusedException(refusal),
        };
    }

    internal static int? OptionalInt(IReadOnlyDictionary<string, JsonElement> properties, string name, PluginPackageRefusal refusal)
    {
        if (!properties.TryGetValue(name, out var value))
        {
            return null;
        }

        return value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number)
            ? number
            : throw new PluginPackageRefusedException(refusal);
    }

    internal static IReadOnlyList<JsonElement> Array(
        IReadOnlyDictionary<string, JsonElement> properties, string name, int maxItems, PluginPackageRefusal refusal)
    {
        if (!properties.TryGetValue(name, out var value))
        {
            return [];
        }

        if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() > maxItems)
        {
            throw new PluginPackageRefusedException(refusal);
        }

        return value.EnumerateArray().ToList();
    }

    internal static IReadOnlyList<string> StringArray(
        IReadOnlyDictionary<string, JsonElement> properties, string name, int maxItems, Func<string, bool> isValid, PluginPackageRefusal refusal)
    {
        var items = Array(properties, name, maxItems, refusal)
            .Select(item => item.ValueKind == JsonValueKind.String && item.GetString() is { } text && isValid(text)
                ? text
                : throw new PluginPackageRefusedException(refusal))
            .ToList();
        return items.Distinct(StringComparer.Ordinal).Count() == items.Count ? items : throw new PluginPackageRefusedException(refusal);
    }
}
