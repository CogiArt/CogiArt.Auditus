// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Application.Vault;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Creates the pairing code: <see cref="VaultDefaults.PairingCodeLength"/> random characters, stored only as a keyed hash
/// (<see cref="VaultSecretGenerator.HashPairingCode(string)"/>) with an expiry of
/// <see cref="VaultDefaults.PairingCodeLifetimeMinutes"/> minutes; the code itself is in the answer once. A new code replaces the
/// waiting one. Nothing is stored or answered (null) when the owner is gone or the asking session ended meanwhile.
/// </summary>
/// <param name="vaults">Stores the hash of the code</param>
/// <param name="owners">Tells the credential version the code is stored against</param>
/// <param name="time">Names the time of creation</param>
public sealed class CreateVaultPairingCodeCommandHandler(
    IChannelVaultRepository vaults, IOwnerAccountRepository owners, TimeProvider time)
    : IRequestHandler<CreateVaultPairingCodeCommand, VaultPairingCodeCreated?>
{
    public async Task<VaultPairingCodeCreated?> Handle(CreateVaultPairingCodeCommand request, CancellationToken cancellationToken)
    {
        if (await owners.FindAsync(cancellationToken) is not { } owner)
        {
            return null;
        }

        var now = time.GetUtcNow().UtcDateTime;
        var code = VaultSecretGenerator.NewPairingCode();
        var expires = now.AddMinutes(VaultDefaults.PairingCodeLifetimeMinutes);
        if (!await vaults.SetPairingCodeForSessionAsync(
                VaultSecretGenerator.HashPairingCode(code), expires, now, request.SessionId, owner.CredentialVersion, cancellationToken))
        {
            return null;
        }

        return new VaultPairingCodeCreated(VaultSecretGenerator.FormatPairingCode(code), expires);
    }
}
