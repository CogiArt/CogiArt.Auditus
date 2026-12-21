// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Application.Constants;

/// <summary>
/// The word the voice reads in place of a pseudonym token that is still in a text, per language of the voice; a language without an
/// entry uses <see cref="FallbackLanguage"/>.
/// </summary>
public static class SpokenWithheldWords
{
    public const string FallbackLanguage = "en";

    public static IReadOnlyDictionary<string, string> ByLanguage { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["de"] = "unbekannt",
        [FallbackLanguage] = "unknown",
        ["fr"] = "inconnu",
        ["it"] = "sconosciuto",
    };

    /// <param name="language">The language of the voice</param>
    /// <returns>The withheld word of that language, or of the fallback language</returns>
    public static string For(string language) => ByLanguage.GetValueOrDefault(language, ByLanguage[FallbackLanguage]);
}
