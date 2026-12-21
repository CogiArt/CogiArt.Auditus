// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.ChannelPlugins;

/// <summary>
/// The rule every secret value of a plugin account must meet before any run: at least <see cref="MinSecretChars"/> characters, so the
/// host can recognise it when an answer repeats it.
/// </summary>
public static class PluginSecretRules
{
    public const int MinSecretChars = 8;

    /// <summary>
    /// The key of the first secret field (in manifest order) whose given value is shorter than <see cref="MinSecretChars"/>, or null;
    /// the account handler answers 400 for that field.
    /// </summary>
    /// <param name="manifest">The plugin's manifest</param>
    /// <param name="secrets">The secret values by field key</param>
    public static string? TooShortField(PluginManifest manifest, IReadOnlyDictionary<string, string> secrets) =>
        manifest.Fields
            .FirstOrDefault(field => field.Type == PluginFieldType.Secret
                && secrets.TryGetValue(field.Key, out var value) && value.Length < MinSecretChars)
            ?.Key;
}
