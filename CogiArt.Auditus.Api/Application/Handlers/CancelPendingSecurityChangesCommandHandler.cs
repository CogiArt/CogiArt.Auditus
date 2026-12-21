// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Cancels the recovery way on the owner's own request (<see cref="RecoveryRestrictionCancel"/>); it leaves no notice, the owner saw what
/// he cancelled.
/// </summary>
/// <param name="cancel">Cancels in one transaction and writes the log</param>
public sealed class CancelPendingSecurityChangesCommandHandler(RecoveryRestrictionCancel cancel)
    : IRequestHandler<CancelPendingSecurityChangesCommand, int>
{
    public Task<int> Handle(CancelPendingSecurityChangesCommand request, CancellationToken cancellationToken) =>
        cancel.CancelAsync(request.Method, request.Device, request.SessionId, cancellationToken, leavesNotice: false);
}
