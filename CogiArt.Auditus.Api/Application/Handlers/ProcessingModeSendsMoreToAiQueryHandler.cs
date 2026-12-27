// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Queries;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// True when the account's messages start to reach the AI, or messages from bots and apps are added to what reaches it. False for an
/// unknown account and for a change the account's kind does not allow.
/// </summary>
/// <param name="repository">Reads the account</param>
public sealed class ProcessingModeSendsMoreToAiQueryHandler(ISourceAccountRepository repository)
    : IRequestHandler<ProcessingModeSendsMoreToAiQuery, bool>
{
    public async Task<bool> Handle(ProcessingModeSendsMoreToAiQuery request, CancellationToken cancellationToken)
    {
        if (request.Mode != SourceProcessingMode.Distill
            || await repository.FindAsync(request.AccountId, cancellationToken) is not { } account
            || !SourceProcessingRules.AllowsModeChoice(account.Kind)
            || !SourceProcessingRules.AllowsAi(account.Kind))
        {
            return false;
        }

        return SourceProcessingRules.EffectiveMode(account.Kind, account.ProcessingMode) != SourceProcessingMode.Distill
            || (request.IncludeBotMessages == true && !account.IncludeBotMessages);
    }
}
