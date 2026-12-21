// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Adds a sender block rule the owner typed in on the settings page. Refused: a full list (<see cref="SenderBlockLimits.MaxRules"/>),
/// a sender that is not a plausible address or domain (<see cref="SenderBlockInputRule.SenderOfOwnerInput"/>), and the whole domain of
/// a recognised service, also its sub-domains (it would hide the service's genuine security notices too; one address of it may be
/// hidden); the twin and cover checks and the merge of narrower rules are those of <see cref="SenderBlockRuleAdder"/>.
/// </summary>
/// <param name="rules">Reads the stored rules</param>
/// <param name="adder">Checks twins and covering rules and stores the rule</param>
public sealed class AddOwnerSenderBlockRuleCommandHandler(ISenderBlockRuleRepository rules, SenderBlockRuleAdder adder)
    : IRequestHandler<AddOwnerSenderBlockRuleCommand, SenderBlockWriteResult>
{
    public async Task<SenderBlockWriteResult> Handle(AddOwnerSenderBlockRuleCommand request, CancellationToken cancellationToken)
    {
        var existing = await rules.ListAsync(cancellationToken);
        if (existing.Count >= SenderBlockLimits.MaxRules)
        {
            return new SenderBlockWriteResult(SenderBlockWriteOutcome.LimitReached);
        }

        var wholeDomain = request.Input.WholeDomain;
        if (SenderBlockInputRule.SenderOfOwnerInput(request.Input.Sender, wholeDomain) is not { } sender)
        {
            return new SenderBlockWriteResult(SenderBlockWriteOutcome.SenderNotValid);
        }

        if (wholeDomain && SenderBlockMatcher.IsKnownServiceHost(sender))
        {
            return new SenderBlockWriteResult(SenderBlockWriteOutcome.DomainOfKnownService);
        }

        var scope = wholeDomain ? SenderBlockScope.Domain : SenderBlockScope.Address;
        return await adder.AddAsync(existing, scope, sender, request.Input.SubjectPhrase, cancellationToken);
    }
}
