// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Queries;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Builds the overview of the channel vault: whether a vault password was set, how many entries hold a stored login (version 1 or
/// higher), the shown names of their services (<see cref="VaultServiceDisplayNames"/>, sorted, each once) and every device, newest first,
/// with its last seen extension version and whether it is too old for this server: an active device that was used and whose last
/// version is below the minimum or was never seen (an extension from before the version header). Right after an update of Auditus a
/// device with a new extension shows as too old until its next request. Without a vault row the overview is empty; the read never creates one.
/// </summary>
/// <param name="vaults">Reads the vault row and the entries</param>
/// <param name="devices">Reads the paired devices</param>
public sealed class GetVaultOverviewQueryHandler(IChannelVaultRepository vaults, IVaultDeviceRepository devices)
    : IRequestHandler<GetVaultOverviewQuery, VaultOverview>
{
    public async Task<VaultOverview> Handle(GetVaultOverviewQuery request, CancellationToken cancellationToken)
    {
        var vault = await vaults.FindAsync(cancellationToken);
        var entries = vault is null ? [] : await vaults.ListEntriesAsync(cancellationToken);
        var stored = entries.Where(entry => entry.Version > 0).ToList();
        var listed = await devices.ListAsync(cancellationToken);
        return new VaultOverview(
            vault?.IsInitialized ?? false,
            stored.Count,
            stored.Select(entry => VaultServiceDisplayNames.Of(entry.ServiceKey)).Distinct(StringComparer.Ordinal).Order(StringComparer.OrdinalIgnoreCase).ToList(),
            listed.Select(device => new VaultDeviceSummary(
                device.Id,
                device.Name,
                device.Label,
                device.Os,
                device.Arch,
                device.CreatedUtc,
                device.LastUsedUtc,
                device.RevokedUtc,
                device.ExtensionVersion,
                IsTooOld(device))).ToList());
    }

    private static bool IsTooOld(VaultDevice device) =>
        device.RevokedUtc is null
        && device.LastUsedUtc is not null
        && VaultExtensionVersionRule.Check(device.ExtensionVersion) == VaultExtensionVersionCheck.ExtensionTooOld;
}
