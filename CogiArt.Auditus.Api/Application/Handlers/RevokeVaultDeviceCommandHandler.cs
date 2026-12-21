// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Revokes a paired browser extension at the current time. The row stays and the browser stays in the list as disconnected until the
/// owner removes it (<see cref="RemoveVaultDeviceCommandHandler"/>); a revoked device is refused at its next request.
/// </summary>
/// <param name="devices">Writes the revocation</param>
/// <param name="time">Names the time of the revocation</param>
public sealed class RevokeVaultDeviceCommandHandler(IVaultDeviceRepository devices, TimeProvider time)
    : IRequestHandler<RevokeVaultDeviceCommand, bool>
{
    public Task<bool> Handle(RevokeVaultDeviceCommand request, CancellationToken cancellationToken) =>
        devices.RevokeAsync(request.Id, time.GetUtcNow().UtcDateTime, cancellationToken);
}
