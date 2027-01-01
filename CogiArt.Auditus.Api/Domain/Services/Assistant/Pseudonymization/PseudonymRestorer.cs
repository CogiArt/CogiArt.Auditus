// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// The return path of the pseudonymisation for text: puts the real values back into what the model wrote. Only the canonical token is
/// accepted (capital prefix, ASCII hyphen, exactly four digits, an optional hyphen with one digit, and for a name an optional lower-case
/// s that stays after the restored name), and only when this turn's map minted it. A canonical token the map does not know stays in the
/// text and is counted when its number can be one of a map (<see cref="PseudonymMap.IsPlausibleNumber"/>; REF-2024 is a reference of its
/// own otherwise), so the caller can refuse a tool call that carries one. A token next to a letter or digit is no token. A code written in another form (other letter case, another separator, fewer digits) is never turned into a value; for the arguments of a tool
/// call it is counted as well when its number starts with a zero or is one the map minted.
/// @param text - What the model wrote
/// @param map - The pseudonyms of this turn
/// @param unknownCount - The number of canonical tokens the map does not know
/// </summary>

using System.Text.RegularExpressions;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Domain.Services.Assistant.Pseudonymization;

public static partial class PseudonymRestorer
{
    private const string TokenPattern =
        PseudonymTokenShape.BoundaryBefore + "(?<prefix>" + PseudonymTokenShape.PrefixAlternation + ")-(?<digits>"
        + PseudonymTokenShape.DigitsPattern + @")(?:-(?<part>\d))?(?<ending>s)?" + PseudonymTokenShape.BoundaryAfter;

    public static string RestoreText(string? text, PseudonymMap map, out int unknownCount) =>
        RestoreText(text, 0, map, out unknownCount);

    internal static string RestoreText(string? text, int startAt, PseudonymMap map, out int unknownCount)
    {
        var unknown = 0;
        if (string.IsNullOrEmpty(text))
        {
            unknownCount = 0;
            return text ?? string.Empty;
        }

        var restored = Token().Replace(text, match => Replace(match, map, ref unknown), -1, startAt);
        unknownCount = unknown;
        return restored;
    }

    /// <summary>Counts the codes that are not written in the canonical form: nothing puts them back, so a tool call may not carry one.</summary>
    internal static int CountOtherForms(string text, PseudonymMap map) => OtherForm().Matches(text).Count(match => IsOtherForm(match, map));

    private static bool IsOtherForm(Match match, PseudonymMap map)
    {
        var separator = match.Groups["separator"].Value;
        var digits = match.Groups["digits"].Value;
        var prefix = match.Groups["prefix"].Value.ToUpperInvariant();
        var canonicalSeparator = PseudonymDefaults.TokenSeparator.ToString();
        if (separator == PseudonymDefaults.NeutralisedSeparator.ToString()
            || (separator == canonicalSeparator && digits.Length == PseudonymDefaults.TokenDigits && match.Groups["prefix"].Value == prefix))
        {
            return false;
        }

        var hyphenated = separator.Length > 0 && !string.IsNullOrWhiteSpace(separator);
        var isWhole = digits.Length == PseudonymDefaults.TokenDigits;
        var startsLikeCode = PseudonymTokenShape.StartsWithZero(digits);
        return (hyphenated && isWhole && startsLikeCode)
            || ((isWhole || (hyphenated && startsLikeCode))
                && map.TryRestore(prefix + canonicalSeparator + digits.PadLeft(PseudonymDefaults.TokenDigits, '0'), out _));
    }

    private static string Replace(Match match, PseudonymMap map, ref int unknown)
    {
        var prefix = match.Groups["prefix"].Value;
        var hasEnding = match.Groups["ending"].Success;
        var isName = string.Equals(prefix, PseudonymDefaults.NamePrefix, StringComparison.Ordinal);
        if (hasEnding && !isName)
        {
            return match.Value;
        }

        var canonical = prefix + PseudonymDefaults.TokenSeparator + match.Groups["digits"].Value
            + (match.Groups["part"].Success ? PseudonymDefaults.TokenSeparator + match.Groups["part"].Value : string.Empty);
        if (map.TryRestore(canonical, out var surface))
        {
            return hasEnding ? surface + PseudonymDefaults.PossessiveEnding : surface;
        }

        unknown += map.IsPlausibleNumber(match.Groups["digits"].Value) ? 1 : 0;
        return match.Value;
    }

    [GeneratedRegex(TokenPattern, RegexOptions.CultureInvariant)]
    private static partial Regex Token();

    [GeneratedRegex(
        PseudonymTokenShape.BoundaryBefore + "(?<prefix>" + PseudonymTokenShape.PrefixAlternation + ")(?<separator>" + PseudonymTokenShape.HyphenLike
        + "|[ ])?(?<digits>" + PseudonymTokenShape.DigitsPattern + "|" + PseudonymTokenShape.ShortDigitsPattern + ")s?" + PseudonymTokenShape.BoundaryAfter,
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OtherForm();
}
