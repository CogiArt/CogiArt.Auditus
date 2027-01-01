// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Exceptions;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Domain.Services.Assistant.Providers;
using CogiArt.Auditus.Api.Domain.Services.Assistant.Pseudonymization;

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>
/// The masking of one message on its way to the model of the mail processing, and the way back. Every field is first made safe
/// (<see cref="PromptFields"/>) and then masked, so a hidden character inside a name cannot carry it past the masking, and Auditus' own
/// labels are never taken for a name. A value the length limit would cut in two is left out. On the way back every code becomes its
/// value again, also one written with another hyphen or in other letter case; text of the message that only looks like a code
/// ("Ref 2026") comes back as it stood there. A code nobody gave out, also a shortened one (NAME-003), is counted and becomes <see cref="WithheldValue"/>, so no code is
/// ever stored. <see cref="None"/> only makes the fields safe: the message goes to a local model as it is.
/// </summary>
internal sealed partial class PromptMask
{
    internal const string WithheldValue = "[…]";

    internal const string Explanation =
        """
        Codes such as NAME-0003, MAIL-0001, TEL-0002, ADDR-0001, URL-0004, IBAN-0001, AHV-0001 or REF-0005 in the message stand for
        real names, addresses and numbers; NAME-0003-1 is one word of the name NAME-0003. Treat a code like the value it stands for and
        copy it exactly where you need it. Never invent, change, translate or explain a code, and never mention that there are codes.
        """;

    private const string ParagraphBreak = "\n\n";
    private const char FirstDigitOfCodes = '0';

    private readonly PseudonymSession? _session;
    private readonly PseudonymMap _map = new();
    private readonly Dictionary<string, string> _foreign = new(StringComparer.Ordinal);

    private PromptMask(PseudonymDictionary? dictionary) =>
        _session = dictionary is null ? null : new PseudonymSession(dictionary, _map);

    internal static PromptMask None { get; } = new(null);

    internal static PromptMask Of(PseudonymDictionary dictionary) => new(dictionary);

    /// <summary>The system text, with the explanation of the codes when the message is masked.</summary>
    internal string SystemText(string text) => _session is null ? text : text + ParagraphBreak + Explanation;

    /// <summary>A field that is a name or an address as a whole; the name of a known service stays readable.</summary>
    internal string Identity(string text, int maxLength)
    {
        var safe = PromptFields.Header(text, maxLength);
        return _session is null || KnownServices.All.Any(service => string.Equals(service.DisplayName, safe.Trim(), StringComparison.OrdinalIgnoreCase))
            ? safe
            : _session.PseudonymizeIdentity(safe);
    }

    /// <summary>A header field with free text, such as the subject.</summary>
    internal string Header(string text, int maxLength) => Masked(text, maxLength, PromptFields.Header);

    /// <param name="text">The text of a message</param>
    /// <param name="maxLength">The most characters of it that go along</param>
    /// <param name="allowLineBreaks">False for a text that must stay on one line</param>
    internal string Body(string text, int maxLength, bool allowLineBreaks) =>
        Masked(text, maxLength, (raw, length) => PromptFields.Body(TextSanitizer.Clean(raw, length, allowLineBreaks)));

    /// <summary>The last look before the request leaves: nothing of a fixed shape (an address, a number) may still stand in it.</summary>
    /// <exception cref="PseudonymRefusedException">Something does; nothing was sent</exception>
    internal LLMProviderRequest Checked(LLMProviderRequest request) =>
        _session is not null && (PseudonymPatterns.HoldsPersonalValue(request.SystemPrompt) || PseudonymPatterns.HoldsPersonalValue(request.Message))
            ? throw new PseudonymRefusedException()
            : request;

    /// <param name="text">One text of the model's answer</param>
    /// <param name="withheld">Counts the codes nobody gave out</param>
    internal string Restore(string text, ref int withheld)
    {
        if (_session is null)
        {
            return text;
        }

        var unknown = 0;
        var restored = CodeLike().Replace(text, match => Value(match, ref unknown));
        withheld += unknown;
        return restored;
    }

    private string Masked(string text, int maxLength, Func<string, int, string> makeSafe)
    {
        var start = makeSafe(text, maxLength);
        if (_session is null)
        {
            return start;
        }

        var whole = makeSafe(text, maxLength + PseudonymDefaults.MaxEntryChars);
        foreach (Match match in CodeLike().Matches(whole))
        {
            _foreign.TryAdd(Canonical(match), match.Value[..^match.Groups["rest"].Length]);
        }

        return _session.PseudonymizeStart(whole, start.Length);
    }

    private string Value(Match match, ref int unknown)
    {
        var code = Canonical(match);
        var exact = match.Value.StartsWith(code, StringComparison.Ordinal);
        if (!exact && _foreign.TryGetValue(code, out var stood))
        {
            return stood + match.Groups["rest"].Value;
        }

        var part = match.Groups["part"];
        if (part.Success && _map.TryRestore(code + PseudonymDefaults.TokenSeparator + part.Value, out var word))
        {
            return word + match.Groups["ending"].Value;
        }

        if (_map.TryRestore(code, out var value))
        {
            var partOfName = code.StartsWith(PseudonymDefaults.NamePrefix, StringComparison.Ordinal);
            return value + (partOfName ? match.Groups["ending"].Value : match.Groups["rest"].Value);
        }

        if (_foreign.TryGetValue(code, out stood))
        {
            return stood + match.Groups["rest"].Value;
        }

        if (!LooksGivenOut(match, exact))
        {
            return match.Value;
        }

        unknown++;
        return WithheldValue;
    }

    private static bool LooksGivenOut(Match match, bool exact)
    {
        var digits = match.Groups["digits"].Value;
        var prefix = match.Groups["prefix"];
        return digits.Length == PseudonymDefaults.TokenDigits
            ? exact || (digits[0] == FirstDigitOfCodes && (char.IsUpper(match.Value[1]) || match.Value[prefix.Length] != ' '))
            : digits[0] == FirstDigitOfCodes || string.Equals(prefix.Value, PseudonymDefaults.NamePrefix, StringComparison.OrdinalIgnoreCase);
    }

    private static string Canonical(Match match) =>
        match.Groups["prefix"].Value.ToUpperInvariant() + PseudonymDefaults.TokenSeparator + match.Groups["digits"].Value;

    [GeneratedRegex(
        PseudonymTokenShape.BoundaryBefore + "(?<prefix>" + PseudonymTokenShape.PrefixAlternation + @")(?:(?:[ ]|" + PseudonymTokenShape.HyphenLike + ")?(?<digits>"
        + PseudonymTokenShape.DigitsPattern + ")|" + PseudonymTokenShape.HyphenLike + "(?<digits>" + PseudonymTokenShape.ShortDigitsPattern + @"))(?!\d)(?<rest>(?:[\-\u2010-\u2013](?<part>\d)(?!\d))?(?<ending>s(?![\p{L}\p{N}]))?)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CodeLike();
}
