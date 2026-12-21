// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Application.Resources;

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>
/// Turns the owner's input for a sender block rule into the stored form: the sender in lower case (the address, or with the whole
/// domain chosen the part after the last "@"), the subject phrase cleaned like an untrusted name (one line, no control or format characters, trimmed; blank is none), and finds a rule
/// that already says the same. A sender the owner types in himself (<see cref="SenderOfOwnerInput"/>) is parsed strictly: one line
/// without spaces, control or format characters, at most <see cref="SenderBlockLimits.MaxSenderLength"/> characters; an address has
/// exactly one "@", a local part of letters, digits and <see cref="SenderBlockLimits.LocalPartSpecials"/> (no dot at its ends, no two
/// dots in a row, at most <see cref="SenderBlockLimits.MaxLocalPartLength"/>) and a domain that is a host name with at least one dot
/// (IDNA with the STD3 rules, at most <see cref="SenderBlockLimits.MaxDomainLength"/>, no trailing dot). It is stored as typed, in
/// lower case, because the matcher compares the stored sender of a mail as it was captured.
/// </summary>
public static class SenderBlockInputRule
{
    private const char Dot = '.';
    private const string DoubleDot = "..";

    /// <returns>The stored sender, or null when the address is not a plausible address (empty, without a domain, or with a space,
    /// control, format or lone surrogate character)</returns>
    public static string? SenderOf(string storedAddress, bool wholeDomain)
    {
        var address = storedAddress.Trim();
        if (address.Length == 0 || address.Any(IsForbiddenCharacter) || SenderBlockMatcher.DomainOf(address) is not { } domain)
        {
            return null;
        }

        return (wholeDomain ? domain : address).ToLowerInvariant();
    }

    /// <param name="raw">The address, or with <paramref name="wholeDomain"/> the domain (an address gives its domain), as typed</param>
    /// <param name="wholeDomain">True names a whole domain instead of one address</param>
    /// <returns>The stored sender, or null when the input is not a plausible address or domain</returns>
    public static string? SenderOfOwnerInput(string? raw, bool wholeDomain)
    {
        var text = raw?.Trim() ?? string.Empty;
        if (text.Length == 0 || text.Length > SenderBlockLimits.MaxSenderLength || text.Any(IsForbiddenCharacter))
        {
            return null;
        }

        var parts = text.Split(SenderBlockLimits.AddressSeparator);
        var isAddress = parts.Length == 2;
        if (parts.Length > 2 || (!isAddress && !wholeDomain) || (isAddress && !IsLocalPart(parts[0])))
        {
            return null;
        }

        var domain = parts[^1];
        if (!IsHostName(domain))
        {
            return null;
        }

        return (wholeDomain ? domain : text).ToLowerInvariant();
    }

    /// <returns>The cleaned phrase, or null when it is blank</returns>
    public static string? SubjectPhraseOf(string? raw)
    {
        var phrase = TextSanitizer.CleanName(raw, SenderBlockLimits.MaxSubjectPhraseLength);
        return phrase.Length == 0 ? null : phrase;
    }

    public static bool IsTaken(IEnumerable<SenderBlockRule> existing, SenderBlockScope scope, string sender, string? phrase) =>
        existing.Any(rule =>
            rule.Scope == scope
            && string.Equals(rule.Sender, sender, StringComparison.OrdinalIgnoreCase)
            && string.Equals(rule.SubjectPhrase ?? string.Empty, phrase ?? string.Empty, StringComparison.OrdinalIgnoreCase));

    public static SenderBlockRuleSummary SummaryOf(SenderBlockRule rule) =>
        new(rule.Id, rule.Channel, rule.Scope, rule.Sender, rule.SubjectPhrase, rule.HitCount, rule.LastHitUtc, rule.CreatedUtc);

    private static bool IsForbiddenCharacter(char character) =>
        char.IsWhiteSpace(character) || char.IsControl(character) || char.IsSurrogate(character)
        || CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.Format;

    private static bool IsLocalPart(string local) =>
        local.Length is > 0 and <= SenderBlockLimits.MaxLocalPartLength
        && local[0] != Dot && local[^1] != Dot
        && !local.Contains(DoubleDot, StringComparison.Ordinal)
        && local.All(character => char.IsLetterOrDigit(character) || SenderBlockLimits.LocalPartSpecials.Contains(character));

    private static bool IsHostName(string domain) =>
        domain.Length is > 0 and <= SenderBlockLimits.MaxDomainLength
        && domain[^1] != Dot
        && MailDomain.Normalize(domain) is { } ascii
        && ascii.Length <= SenderBlockLimits.MaxDomainLength
        && ascii.Contains(Dot)
        && ascii[^1] != Dot;
}
