// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Reads the version with <see cref="VaultExtensionVersionRule"/>, stores a well-formed one as the device's last seen version (also
/// when it is too old, so the owner sees in the settings which browser needs the new extension; a malformed or missing one is never
/// stored) and answers whether it is new enough.
/// </summary>
/// <param name="devices">Stores the last seen version</param>
public sealed class CheckVaultExtensionVersionCommandHandler(IVaultDeviceRepository devices)
    : IRequestHandler<CheckVaultExtensionVersionCommand, VaultExtensionVersionCheck>
{
    public async Task<VaultExtensionVersionCheck> Handle(CheckVaultExtensionVersionCommand request, CancellationToken cancellationToken)
    {
        var version = VaultExtensionVersionRule.Read(request.Version);
        if (version is not null)
        {
            await devices.RecordExtensionVersionAsync(request.DeviceId, version, cancellationToken);
        }

        return VaultExtensionVersionRule.Check(version);
    }
}
