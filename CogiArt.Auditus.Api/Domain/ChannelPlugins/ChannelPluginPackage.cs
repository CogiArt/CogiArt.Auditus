// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.ChannelPlugins;

/// <summary>
/// A read and validated channel plugin package. The string form names id, version and signature state only.
/// </summary>
/// <param name="Manifest">The validated manifest</param>
/// <param name="Script">The text of <c>plugin.js</c> (never executed by the reader)</param>
/// <param name="Texts">The translations by language</param>
/// <param name="Sha256">Lower-case hex SHA-256 of the ZIP bytes</param>
/// <param name="IsSigned">True when the signature verified with the compiled-in key</param>
public sealed record ChannelPluginPackage(
    PluginManifest Manifest, string Script, IReadOnlyDictionary<string, PluginTexts> Texts, string Sha256, bool IsSigned)
{
    /// <summary>
    /// The name in a language, falling back to the manifest.
    /// </summary>
    /// <param name="language">A two-letter language</param>
    public string NameIn(string? language) => TextsIn(language)?.Name ?? Manifest.Name;

    /// <summary>
    /// The description in a language, falling back to the manifest.
    /// </summary>
    /// <param name="language">A two-letter language</param>
    public string DescriptionIn(string? language) => TextsIn(language)?.Description ?? Manifest.Description;

    /// <summary>
    /// The fields with label and help in a language, falling back to the manifest.
    /// </summary>
    /// <param name="language">A two-letter language</param>
    public IReadOnlyList<PluginField> FieldsIn(string? language)
    {
        var texts = TextsIn(language);
        return Manifest.Fields
            .Select(field => field with
            {
                Label = texts?.Labels.GetValueOrDefault(field.Key) ?? field.Label,
                Help = texts?.Helps.GetValueOrDefault(field.Key) ?? field.Help,
            })
            .ToList();
    }

    private PluginTexts? TextsIn(string? language) => language is not null && Texts.TryGetValue(language, out var texts) ? texts : null;

    private bool PrintMembers(System.Text.StringBuilder builder)
    {
        builder.Append(nameof(Manifest.Id)).Append(" = ").Append(Manifest.Id).Append(", ")
            .Append(nameof(Manifest.Version)).Append(" = ").Append(Manifest.Version).Append(", ")
            .Append(nameof(IsSigned)).Append(" = ").Append(IsSigned);
        return true;
    }
}
