// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Decides whether the model's greeting may be shown, and cleans it. A text is refused when it is empty, longer than
/// <see cref="StartGreetingDefaults.MaxChars"/> characters or <see cref="StartGreetingDefaults.MaxLines"/> lines, holds a run of digits
/// that is not one of the numbers the request carried, a pseudonym token such as NAME-0003, an address (a link, a bare domain such as
/// example.org, a mail address, a slash or a back slash) or markup (angle brackets, braces, brackets, asterisks, hash signs, back
/// ticks, pipes), a control character other than a line break, or an invisible format character (zero width, bidirectional override).
/// A text must also end a sentence: its last character, after any closing quotation marks, is a full stop, an exclamation mark, a
/// question mark or an ellipsis (the sentence ends of German, English, French and Italian), so an answer the model stopped in the
/// middle of a word or sentence is refused even when the provider did not report the cut.
/// A dot followed by a space, as at the end of a sentence or in "z.B.", is not a domain.
/// Numbers that the model writes as words are not checked: the prompt asks for digits.
/// @param text - The text of the model's answer
/// @param sentNumbers - The numbers the request carried, as digits
/// </summary>

using System.Globalization;
using System.Text.RegularExpressions;
using CogiArt.Auditus.Api.Domain.Services.Assistant.Pseudonymization;

namespace CogiArt.Auditus.Api.Application.Assistant.Greeting;

internal static partial class StartGreetingValidator
{
    private const string ForbiddenCharacters = "<>{}[]*#`|@/\\";
    private const string DigitRun = @"\d+";
    private const string TokenPattern = "(?:" + PseudonymTokenShape.PrefixAlternation + @")-\d{4}";
    private const string LinkPattern = @"(?:https?:|www\.)";
    private const string DomainPattern = @"[a-z0-9-]\.[a-z]{2,}\b";
    private const char LineBreak = '\n';
    private const char CarriageReturn = '\r';
    private const string SentenceEnds = ".!?\u2026";
    private static readonly char[] ClosingQuotes = ['"', '\'', '\u00BB', '\u00AB', '\u201C', '\u201D', '\u2018', '\u2019', '\u2039', '\u203A'];

    internal static string? Accept(string? answer, IReadOnlySet<string> sentNumbers)
    {
        var text = Clean(answer);
        if (text.Length == 0 || text.Length > StartGreetingDefaults.MaxChars || !EndsSentence(text))
        {
            return null;
        }

        if (text.Split(LineBreak).Length > StartGreetingDefaults.MaxLines
            || text.Any(character => char.IsControl(character) && character != LineBreak)
            || text.Any(character => char.GetUnicodeCategory(character) == UnicodeCategory.Format)
            || text.IndexOfAny(ForbiddenCharacters.ToCharArray()) >= 0
            || Token().IsMatch(text)
            || Link().IsMatch(text)
            || Domain().IsMatch(text))
        {
            return null;
        }

        return Digits().Matches(text).All(match => sentNumbers.Contains(match.Value)) ? text : null;
    }

    private static bool EndsSentence(string text)
    {
        var core = text.TrimEnd(ClosingQuotes);
        return core.Length > 0 && SentenceEnds.Contains(core[^1], StringComparison.Ordinal);
    }

    private static string Clean(string? answer) =>
        (answer ?? string.Empty).Replace(CarriageReturn.ToString(), string.Empty, StringComparison.Ordinal).Trim();

    [GeneratedRegex(DigitRun, RegexOptions.CultureInvariant)]
    private static partial Regex Digits();

    [GeneratedRegex(TokenPattern, RegexOptions.CultureInvariant)]
    private static partial Regex Token();

    [GeneratedRegex(LinkPattern, RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex Link();

    [GeneratedRegex(DomainPattern, RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex Domain();
}
