// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Cancels a pending Discourse authorisation; an unknown attempt is ignored.
/// </summary>
/// <param name="authorisation">Holds the pending attempts</param>
public sealed class CancelDiscourseAuthorisationCommandHandler(IDiscourseAuthorisation authorisation) : IRequestHandler<CancelDiscourseAuthorisationCommand>
{
    public Task<Unit> Handle(CancelDiscourseAuthorisationCommand request, CancellationToken cancellationToken)
    {
        authorisation.Cancel(request.AttemptId);
        return Unit.Task;
    }
}
