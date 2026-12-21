// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>
/// The last step of both ways to add a sender block rule (from a mail note, or typed in on the settings page): cleans the subject
/// phrase, refuses a twin and a rule a broader stored rule already covers (naming that rule), and stores the rule together with the
/// removal of the narrower rules it covers (their hits are added to it). The time is the UTC system time.
/// </summary>
/// <param name="rules">Stores the rules</param>
/// <param name="time">Names the time of the change</param>
public sealed class SenderBlockRuleAdder(ISenderBlockRuleRepository rules, TimeProvider time)
{
    /// <param name="existing">The stored rules, read by the caller for its limit check</param>
    /// <param name="scope">One address or a whole domain</param>
    /// <param name="sender">The stored sender, already checked and in lower case</param>
    /// <param name="rawPhrase">The subject phrase as sent; null or blank is none</param>
    public async Task<SenderBlockWriteResult> AddAsync(
        IReadOnlyList<SenderBlockRule> existing, SenderBlockScope scope, string sender, string? rawPhrase,
        CancellationToken cancellationToken)
    {
        var phrase = SenderBlockInputRule.SubjectPhraseOf(rawPhrase);
        var plan = SenderBlockRulePlanner.Plan(existing, scope, sender, phrase);
        if (plan.Outcome != SenderBlockWriteOutcome.Saved)
        {
            return new SenderBlockWriteResult(plan.Outcome, CoveringRule: SummaryOrNull(plan.CoveringRule));
        }

        var rule = new SenderBlockRule
        {
            Id = Guid.NewGuid(),
            Channel = SenderBlockChannel.Mail,
            Scope = scope,
            Sender = sender,
            SubjectPhrase = phrase,
            CreatedUtc = time.GetUtcNow().UtcDateTime,
        };
        var merged = await rules.AddAsync(rule, plan.Covered.Select(covered => covered.Id).ToList(), cancellationToken);
        return new SenderBlockWriteResult(SenderBlockWriteOutcome.Saved, SenderBlockInputRule.SummaryOf(rule), MergedCount: merged);
    }

    public static SenderBlockRuleSummary? SummaryOrNull(SenderBlockRule? rule) =>
        rule is null ? null : SenderBlockInputRule.SummaryOf(rule);
}
