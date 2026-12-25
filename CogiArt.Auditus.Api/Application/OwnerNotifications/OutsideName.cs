// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using CogiArt.Auditus.Api.Domain.Constants;

namespace CogiArt.Auditus.Api.Application.OwnerNotifications;

/// <summary>
/// Makes a name another app or service gave itself safe for a message: letters, digits, spaces and a few harmless signs stay,
/// everything else becomes a space. So the name cannot leave its quotation marks, start a line, turn the reading direction with a
/// control character or hold what a messenger makes a link of (an address, a mention, a tag or a command).
/// </summary>
public static class OutsideName
{
    /// <summary>Stands for a name nothing is left of.</summary>
    public const string Unknown = "?";

    private const string HarmlessSigns = "-_()&',";

    /// <param name="name">Text from outside that may hold anything</param>
    /// <returns>At most <see cref="FieldLimits.SecurityNoticeNameLength"/> characters, never empty; cleaning it again changes nothing</returns>
    public static string Clean(string? name)
    {
        var kept = new StringBuilder();
        foreach (var rune in (name ?? string.Empty).EnumerateRunes())
        {
            if (kept.Length + rune.Utf16SequenceLength > FieldLimits.SecurityNoticeNameLength)
            {
                break;
            }

            if (IsKept(rune))
            {
                kept.Append(rune.ToString());
            }
            else if (kept.Length > 0 && kept[^1] != ' ')
            {
                kept.Append(' ');
            }
        }

        var cleaned = kept.ToString().Trim();
        return cleaned.Length == 0 ? Unknown : cleaned;
    }

    private static bool IsKept(Rune rune) =>
        Rune.IsLetterOrDigit(rune)
        || Rune.GetUnicodeCategory(rune) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark
        || (rune.IsAscii && HarmlessSigns.Contains((char)rune.Value));
}
