// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Stores the ciphertext of a vault entry. A nonce that is not <see cref="VaultDefaults.IvBytes"/> bytes or a ciphertext outside
/// <see cref="VaultDefaults.MinEntryCiphertextBytes"/> to <see cref="VaultDefaults.MaxEntryCiphertextBytes"/> bytes is refused before
/// anything is stored. Otherwise the repository writes it only as the next version of the entry: another version is a conflict, an
/// unknown id is not found.
/// </summary>
/// <param name="vaults">Writes the entry by a conditional update</param>
/// <param name="time">Names the time of the change</param>
public sealed class StoreVaultEntryCommandHandler(IChannelVaultRepository vaults, TimeProvider time)
    : IRequestHandler<StoreVaultEntryCommand, StoreVaultEntryResult>
{
    public Task<StoreVaultEntryResult> Handle(StoreVaultEntryCommand request, CancellationToken cancellationToken)
    {
        var input = request.Input;
        if (input.Iv is not { Length: VaultDefaults.IvBytes } iv
            || input.Ciphertext is not { Length: >= VaultDefaults.MinEntryCiphertextBytes and <= VaultDefaults.MaxEntryCiphertextBytes } ciphertext)
        {
            return Task.FromResult(StoreVaultEntryResult.CiphertextInvalid);
        }

        return vaults.StoreEntryAsync(request.Id, input.Version, iv, ciphertext, time.GetUtcNow().UtcDateTime, cancellationToken);
    }
}
