// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>
/// Places a new or changed sender block rule among the stored ones with <see cref="SenderBlockCoverage"/>: a rule that says the same
/// as another is a twin, a rule another one already covers is refused with that rule, and the stored rules the new one covers are
/// named so they can be merged into it. The rule itself (<paramref name="exceptId"/> for a change) is never compared with itself.
/// </summary>
public static class SenderBlockRulePlanner
{
    /// <param name="existing">The stored rules</param>
    /// <param name="scope">Scope of the new or changed rule</param>
    /// <param name="sender">Stored sender of the new or changed rule</param>
    /// <param name="phrase">Cleaned subject phrase; null for none</param>
    /// <param name="exceptId">The id of the changed rule; null for a new one</param>
    public static SenderBlockRulePlan Plan(
        IReadOnlyList<SenderBlockRule> existing, SenderBlockScope scope, string sender, string? phrase, Guid? exceptId = null)
    {
        var others = existing.Where(rule => rule.Id != exceptId).ToList();
        if (SenderBlockInputRule.IsTaken(others, scope, sender, phrase))
        {
            return new SenderBlockRulePlan(SenderBlockWriteOutcome.AlreadyExists, null, []);
        }

        if (others.FirstOrDefault(rule => SenderBlockCoverage.Covers(rule, SenderBlockChannel.Mail, scope, sender, phrase)) is { } covering)
        {
            return new SenderBlockRulePlan(SenderBlockWriteOutcome.CoveredByRule, covering, []);
        }

        var candidate = new SenderBlockRule { Channel = SenderBlockChannel.Mail, Scope = scope, Sender = sender, SubjectPhrase = phrase };
        return new SenderBlockRulePlan(
            SenderBlockWriteOutcome.Saved, null, others.Where(rule => SenderBlockCoverage.Covers(candidate, rule)).ToList());
    }
}
