// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Deletes the row of a revoked browser, so it leaves the list. An active browser is refused: it must be disconnected first. No other
/// table refers to a device, so the stored logins, the vault and the other browsers stay as they are.
/// </summary>
/// <param name="devices">Deletes the row</param>
public sealed class RemoveVaultDeviceCommandHandler(IVaultDeviceRepository devices)
    : IRequestHandler<RemoveVaultDeviceCommand, RemoveVaultDeviceResult>
{
    public Task<RemoveVaultDeviceResult> Handle(RemoveVaultDeviceCommand request, CancellationToken cancellationToken) =>
        devices.RemoveRevokedAsync(request.Id, cancellationToken);
}
