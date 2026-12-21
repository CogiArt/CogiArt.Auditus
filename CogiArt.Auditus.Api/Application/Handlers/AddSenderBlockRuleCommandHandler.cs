// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Adds a sender block rule made from a mail note. The sender comes from the note's stored reference, never from the client. Refused:
/// a full list (<see cref="SenderBlockLimits.MaxRules"/>), an unknown note, a note that is not from a mailbox, a note whose sender was
/// judged forged (a rule would hide the genuine sender's mail), the whole domain of a recognised service, judged by the domain whatever
/// the verdict (it would hide the service's
/// genuine security notices too; one address of it may be hidden) and an address without a domain; the twin and cover checks and the
/// merge of narrower rules are those of <see cref="SenderBlockRuleAdder"/>.
/// </summary>
/// <param name="rules">Reads the stored rules</param>
/// <param name="messages">Reads the note the rule is made from</param>
/// <param name="adder">Checks twins and covering rules and stores the rule</param>
public sealed class AddSenderBlockRuleCommandHandler(
    ISenderBlockRuleRepository rules, IMessageRepository messages, SenderBlockRuleAdder adder)
    : IRequestHandler<AddSenderBlockRuleCommand, SenderBlockWriteResult>
{
    public async Task<SenderBlockWriteResult> Handle(AddSenderBlockRuleCommand request, CancellationToken cancellationToken)
    {
        var existing = await rules.ListAsync(cancellationToken);
        if (existing.Count >= SenderBlockLimits.MaxRules)
        {
            return new SenderBlockWriteResult(SenderBlockWriteOutcome.LimitReached);
        }

        if (request.Input.MessageRefId is not { } messageRefId
            || await messages.FindNoteAsync(messageRefId, cancellationToken) is not { } note)
        {
            return new SenderBlockWriteResult(SenderBlockWriteOutcome.NotFound);
        }

        if (!note.FromMailbox)
        {
            return new SenderBlockWriteResult(SenderBlockWriteOutcome.NotAMailNote);
        }

        if (note.ServiceAuthenticity == ServiceAuthenticity.Failed)
        {
            return new SenderBlockWriteResult(SenderBlockWriteOutcome.ForgedSender);
        }

        if (request.Input.WholeDomain && (note.ServiceKey is not null || note.KnownServiceDomain))
        {
            return new SenderBlockWriteResult(SenderBlockWriteOutcome.DomainOfKnownService);
        }

        var scope = request.Input.WholeDomain ? SenderBlockScope.Domain : SenderBlockScope.Address;
        if (SenderBlockInputRule.SenderOf(note.SenderAddress, request.Input.WholeDomain) is not { } sender)
        {
            return new SenderBlockWriteResult(SenderBlockWriteOutcome.SenderNotValid);
        }

        return await adder.AddAsync(existing, scope, sender, request.Input.SubjectPhrase, cancellationToken);
    }
}
