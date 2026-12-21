// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Changes the subject phrase of a sender block rule (blank removes it); refused for an unknown rule, when another rule would then say
/// the same, and when another, broader rule would then cover it (naming that rule). A rule that becomes broader takes over the
/// narrower rules it now covers in the same transaction (their hits are added to it).
/// </summary>
/// <param name="rules">Stores the rules</param>
public sealed class UpdateSenderBlockRuleCommandHandler(ISenderBlockRuleRepository rules)
    : IRequestHandler<UpdateSenderBlockRuleCommand, SenderBlockWriteResult>
{
    public async Task<SenderBlockWriteResult> Handle(UpdateSenderBlockRuleCommand request, CancellationToken cancellationToken)
    {
        var existing = await rules.ListAsync(cancellationToken);
        if (existing.FirstOrDefault(rule => rule.Id == request.Id) is not { } stored)
        {
            return new SenderBlockWriteResult(SenderBlockWriteOutcome.NotFound);
        }

        var phrase = SenderBlockInputRule.SubjectPhraseOf(request.Input.SubjectPhrase);
        var plan = SenderBlockRulePlanner.Plan(existing, stored.Scope, stored.Sender, phrase, stored.Id);
        if (plan.Outcome != SenderBlockWriteOutcome.Saved)
        {
            return new SenderBlockWriteResult(plan.Outcome, CoveringRule: SenderBlockRuleAdder.SummaryOrNull(plan.CoveringRule));
        }

        var merged = await rules.UpdateSubjectPhraseAsync(
            stored.Id, phrase, plan.Covered.Select(covered => covered.Id).ToList(), cancellationToken);
        return merged is { } count
            ? new SenderBlockWriteResult(SenderBlockWriteOutcome.Saved, MergedCount: count)
            : new SenderBlockWriteResult(SenderBlockWriteOutcome.NotFound);
    }
}
