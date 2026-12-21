// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Stores the owner's label of a paired browser after <see cref="VaultDeviceNameRule"/> accepted it with
/// <see cref="VaultDefaults.DeviceLabelLength"/>. A label only tells the owner's browsers apart and opens nothing, so a revoked browser may
/// be renamed too and the rename needs no fresh sign-in.
/// </summary>
/// <param name="devices">Stores the label</param>
public sealed class RenameVaultDeviceCommandHandler(IVaultDeviceRepository devices)
    : IRequestHandler<RenameVaultDeviceCommand, RenameVaultDeviceResult>
{
    public async Task<RenameVaultDeviceResult> Handle(RenameVaultDeviceCommand request, CancellationToken cancellationToken)
    {
        if (VaultDeviceNameRule.Normalize(request.Label, VaultDefaults.DeviceLabelLength) is not { } label)
        {
            return RenameVaultDeviceResult.LabelInvalid;
        }

        return await devices.RenameAsync(request.Id, label, cancellationToken)
            ? RenameVaultDeviceResult.Renamed
            : RenameVaultDeviceResult.NotFound;
    }
}
