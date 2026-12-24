// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Application.Vault;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Exchanges the pairing code for a device token. The origin must be an extension origin, the name must pass
/// <see cref="VaultDeviceNameRule"/> with <see cref="VaultDefaults.DeviceNameLength"/> and a label that is not blank must pass it with
/// <see cref="VaultDefaults.DeviceLabelLength"/>; all are checked before the code is touched, so a refusal never burns the code. An
/// unlisted platform value is stored as unknown (<see cref="VaultDevicePlatforms"/>), never refused. A code that cannot be one is refused without a repository call; a valid code is used once.
/// At most <see cref="VaultDefaults.MaxActiveDevices"/> devices may be active: at the limit the exchange is refused before the code is
/// touched, so the code stays usable after a revocation; the count and the insert are still one atomic step of the repository.
/// The code is used before the device is stored, so the device is kept only when the owner row, locked, still has the credential
/// version read before the code was used: a reset in between leaves no paired extension.
/// Only the hash of the token is stored, bound to the origin; the token string is in the answer once.
/// </summary>
/// <param name="vaults">Uses the waiting pairing code</param>
/// <param name="devices">Stores the device and counts the active ones</param>
/// <param name="owners">Tells the credential version before the code is used</param>
/// <param name="time">Names the time of the exchange</param>
public sealed class ExchangeVaultPairingCodeCommandHandler(
    IChannelVaultRepository vaults, IVaultDeviceRepository devices, IOwnerAccountRepository owners, TimeProvider time)
    : IRequestHandler<ExchangeVaultPairingCodeCommand, ExchangeVaultPairingCodeOutcome>
{
    public async Task<ExchangeVaultPairingCodeOutcome> Handle(ExchangeVaultPairingCodeCommand request, CancellationToken cancellationToken)
    {
        if (!ExtensionOriginRule.IsExtensionOrigin(request.Origin))
        {
            return Refused(ExchangeVaultPairingCodeResult.OriginInvalid);
        }

        var name = VaultDeviceNameRule.Normalize(request.Input.DeviceName, VaultDefaults.DeviceNameLength);
        var labelGiven = !string.IsNullOrWhiteSpace(request.Input.Label);
        var label = labelGiven ? VaultDeviceNameRule.Normalize(request.Input.Label, VaultDefaults.DeviceLabelLength) : null;
        if (name is null || (labelGiven && label is null))
        {
            return Refused(ExchangeVaultPairingCodeResult.NameInvalid);
        }

        var code = VaultSecretGenerator.NormalizePairingCode(request.Input.Code);
        if (code is null)
        {
            return Refused(ExchangeVaultPairingCodeResult.CodeInvalid);
        }

        if (await devices.CountActiveAsync(cancellationToken) >= VaultDefaults.MaxActiveDevices)
        {
            return Refused(ExchangeVaultPairingCodeResult.TooManyDevices);
        }

        var readVersion = (await owners.FindAsync(cancellationToken))?.CredentialVersion;
        var now = time.GetUtcNow().UtcDateTime;
        if (!await vaults.ConsumePairingCodeAsync(VaultSecretGenerator.HashPairingCode(code), now, cancellationToken))
        {
            return Refused(ExchangeVaultPairingCodeResult.CodeInvalid);
        }

        var token = VaultSecretGenerator.NewDeviceToken();
        var device = new VaultDevice
        {
            Id = Guid.NewGuid(),
            Name = name,
            Label = label,
            Os = VaultDevicePlatforms.KnownOs(request.Input.Os),
            Arch = VaultDevicePlatforms.KnownArch(request.Input.Arch),
            TokenHash = token.Hash,
            Origin = request.Origin!,
            CreatedUtc = now,
        };
        if (!await devices.AddWithinLimitAsync(device, VaultDefaults.MaxActiveDevices, cancellationToken))
        {
            return Refused(ExchangeVaultPairingCodeResult.TooManyDevices);
        }

        if (!await devices.KeepIfOwnerUnchangedAsync(device.Id, readVersion, CancellationToken.None))
        {
            return Refused(ExchangeVaultPairingCodeResult.CodeInvalid);
        }

        return new ExchangeVaultPairingCodeOutcome(
            ExchangeVaultPairingCodeResult.Paired, new VaultDeviceTokenIssued(device.Id, token.PlainKey));
    }

    private static ExchangeVaultPairingCodeOutcome Refused(ExchangeVaultPairingCodeResult result) => new(result, null);
}
