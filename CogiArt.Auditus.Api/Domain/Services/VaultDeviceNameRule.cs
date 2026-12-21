// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Globalization;
using System.Text;

namespace CogiArt.Auditus.Api.Domain.Services;

/// <summary>
/// The one rule for the words that name a paired browser: the browser line the extension sends at pairing and the label the owner
/// gives it (at pairing or later in Auditus). The text is trimmed and must then be one to <c>maxLength</c> UTF-16 units of well-formed
/// text (no lone surrogate) without a control, format, line or paragraph separator or unassigned code point, read code point by code
/// point so a format character outside the basic plane (a tag character) counts too; a name can never hide or reorder what the list
/// shows.
/// </summary>
public static class VaultDeviceNameRule
{
    private static readonly UnicodeCategory[] HiddenCategories =
    [
        UnicodeCategory.Control, UnicodeCategory.Format, UnicodeCategory.LineSeparator, UnicodeCategory.ParagraphSeparator,
        UnicodeCategory.OtherNotAssigned,
    ];

    /// <param name="value">The text a client sent, or null</param>
    /// <param name="maxLength">The longest text allowed after trimming</param>
    /// <returns>The trimmed text to store, or null when it is empty, too long, malformed or holds a hidden character</returns>
    public static string? Normalize(string? value, int maxLength)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) || trimmed.Length > maxLength || HasHidden(trimmed) ? null : trimmed;
    }

    private static bool HasHidden(string text)
    {
        var rest = text.AsSpan();
        while (!rest.IsEmpty)
        {
            if (Rune.DecodeFromUtf16(rest, out var rune, out var used) != OperationStatus.Done
                || HiddenCategories.Contains(Rune.GetUnicodeCategory(rune)))
            {
                return true;
            }

            rest = rest[used..];
        }

        return false;
    }
}
