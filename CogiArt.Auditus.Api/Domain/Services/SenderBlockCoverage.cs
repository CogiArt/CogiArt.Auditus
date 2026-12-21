// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Api.Domain.Services;

/// <summary>
/// Decides whether one sender block rule already holds back every mail another would, with the semantics of
/// <see cref="SenderBlockMatcher"/>: the same channel; the sender is the same address, or the broader rule names a domain that is the
/// same domain or the part after the last "@" of the narrower address (that domain only, not its sub-domains), letter case ignored;
/// the broader rule has no subject phrase, or the narrower phrase contains the broader one (letter case ignored), because every subject
/// that contains the narrower phrase then contains the broader one too. Two rules that say the same cover each other.
/// </summary>
public static class SenderBlockCoverage
{
    /// <param name="broader">The rule that may cover</param>
    /// <param name="channel">Channel of the rule that may be covered</param>
    /// <param name="scope">Scope of the rule that may be covered</param>
    /// <param name="sender">Stored sender of the rule that may be covered</param>
    /// <param name="phrase">Stored subject phrase of the rule that may be covered; null for none</param>
    public static bool Covers(SenderBlockRule broader, SenderBlockChannel channel, SenderBlockScope scope, string sender, string? phrase) =>
        broader.Channel == channel
        && SenderCovers(broader, scope, sender)
        && SubjectCovers(broader.SubjectPhrase, phrase);

    public static bool Covers(SenderBlockRule broader, SenderBlockRule narrower) =>
        Covers(broader, narrower.Channel, narrower.Scope, narrower.Sender, narrower.SubjectPhrase);

    private static bool SenderCovers(SenderBlockRule broader, SenderBlockScope scope, string sender) => (broader.Scope, scope) switch
    {
        (SenderBlockScope.Address, SenderBlockScope.Address) or (SenderBlockScope.Domain, SenderBlockScope.Domain) =>
            string.Equals(broader.Sender, sender, StringComparison.OrdinalIgnoreCase),
        (SenderBlockScope.Domain, SenderBlockScope.Address) =>
            SenderBlockMatcher.DomainOf(sender) is { } domain && string.Equals(broader.Sender, domain, StringComparison.OrdinalIgnoreCase),
        _ => false,
    };

    private static bool SubjectCovers(string? broaderPhrase, string? phrase) =>
        string.IsNullOrEmpty(broaderPhrase) || (phrase is not null && phrase.Contains(broaderPhrase, StringComparison.OrdinalIgnoreCase));
}
