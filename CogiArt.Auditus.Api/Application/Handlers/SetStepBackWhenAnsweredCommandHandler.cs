// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Stores the answered switch of an account. Only that column is written; the notes keep their stored answered flag, so switching
/// back on restores the state at once (design D17). Nothing is logged.
/// </summary>
/// <param name="repository">Writes the switch</param>
public sealed class SetStepBackWhenAnsweredCommandHandler(ISourceAccountRepository repository)
    : IRequestHandler<SetStepBackWhenAnsweredCommand, SetStepBackWhenAnsweredResult>
{
    public async Task<SetStepBackWhenAnsweredResult> Handle(SetStepBackWhenAnsweredCommand request, CancellationToken cancellationToken) =>
        await repository.SaveStepBackWhenAnsweredAsync(request.AccountId, request.Enabled, cancellationToken)
            ? SetStepBackWhenAnsweredResult.Changed
            : SetStepBackWhenAnsweredResult.UnknownAccount;
}
