// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Cancels a pending Misskey authorisation; an unknown attempt is ignored.
/// </summary>
/// <param name="authorisation">Holds the pending attempts</param>
public sealed class CancelMisskeyAuthorisationCommandHandler(IMisskeyAuthorisation authorisation) : IRequestHandler<CancelMisskeyAuthorisationCommand>
{
    public Task<Unit> Handle(CancelMisskeyAuthorisationCommand request, CancellationToken cancellationToken)
    {
        authorisation.Cancel(request.AttemptId);
        return Unit.Task;
    }
}
