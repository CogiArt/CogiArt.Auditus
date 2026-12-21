// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.ChannelPlugins;

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>
/// Whether an update would drop or retype a field an account uses (design section 4, refusal <c>fieldInUse</c>). A non-secret field is
/// in use when a stored account has a value for it; a secret field is in use as soon as the plugin has an account, because its stored
/// values are encrypted and not read for this. When the installed package no longer reads, a stored setting key the candidate does not
/// name counts as in use.
/// </summary>
public static class PluginFieldUse
{
    /// <param name="installed">The installed manifest, or null when its package no longer reads</param>
    /// <param name="candidate">The manifest of the update</param>
    /// <param name="storedSettings">The stored settings JSON of every account of the plugin</param>
    public static bool AnyInUse(PluginManifest? installed, PluginManifest candidate, IReadOnlyList<string> storedSettings)
    {
        var used = storedSettings
            .Select(PluginFieldValues.Read)
            .SelectMany(values => values ?? [])
            .Where(entry => entry.Value.Length > 0)
            .Select(entry => entry.Key)
            .ToHashSet(StringComparer.Ordinal);
        if (installed is null)
        {
            return used.Any(key => candidate.Fields.All(field => field.Key != key));
        }

        return PluginAccessSummary.DroppedOrRetypedFields(installed, candidate).Any(key =>
            used.Contains(key)
            || (storedSettings.Count > 0 && installed.Fields.Any(field => field.Key == key && field.Type == PluginFieldType.Secret)));
    }
}
