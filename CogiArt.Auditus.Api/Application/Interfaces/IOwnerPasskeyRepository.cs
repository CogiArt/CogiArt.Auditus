// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Api.Application.Interfaces;

/// <summary>
/// Self-committing access to the passkeys of the owner (<c>owner_passkey</c>, login design §5). The signature counter and the last use
/// are written by a conditional update, so two parallel uses of the same counter value cannot both pass.
/// </summary>
public interface IOwnerPasskeyRepository
{
    /// <summary>The passkeys of the owner, the oldest first.</summary>
    Task<IReadOnlyList<OwnerPasskey>> ListAsync(CancellationToken cancellationToken);

    /// <param name="credentialId">The credential id the authenticator named</param>
    /// <returns>The passkey with this credential id, or null</returns>
    Task<OwnerPasskey?> FindByCredentialIdAsync(byte[] credentialId, CancellationToken cancellationToken);

    /// <summary>
    /// Adds a passkey while the owner exists, the credential id is new and the owner has fewer than <paramref name="maxPasskeys"/>
    /// passkeys, the registering session is still active and the credential version is still the read one, in one transaction that locks the owner row. A passkey still in its wait
    /// (<see cref="OwnerPasskey.UntrustedUntilUtc"/>) gets its waiting row (kind <see cref="Domain.Enums.SignInEventKind.PasskeyAdded"/>)
    /// in the same transaction, for the list of announced changes and the reminders.
    /// </summary>
    /// <param name="passkey">The new passkey</param>
    /// <param name="maxPasskeys">How many passkeys the owner may keep, the new one included</param>
    /// <param name="sessionId">The registering session</param>
    /// <param name="readCredentialVersion">The credential version of the owner row the request read</param>
    /// <returns><see cref="PasskeyResult.Done"/>; else nothing is written: <see cref="PasskeyResult.SessionEnded"/> when the owner is gone or
    /// the session ended, <see cref="PasskeyResult.LimitReached"/> when the id is known or the limit is reached,
    /// <see cref="PasskeyResult.MoveRunning"/> while the sign-in is being moved to another app</returns>
    /// <exception cref="Domain.Exceptions.AccessDataMovedException">The session counts, but the version moved</exception>
    Task<PasskeyResult> AddAsync(
        OwnerPasskey passkey, int maxPasskeys, Guid sessionId, long readCredentialVersion, CancellationToken cancellationToken);

    /// <summary>Writes the new signature counter and the last use, only while the stored counter is still
    /// <paramref name="expectedSignCount"/>.</summary>
    /// <param name="id">The passkey</param>
    /// <param name="expectedSignCount">The counter the assertion was checked against</param>
    /// <param name="newSignCount">The counter the authenticator signed</param>
    /// <param name="usedUtc">The moment of the use</param>
    /// <returns>False when the passkey is gone or another use came first</returns>
    Task<bool> RecordUseAsync(Guid id, long expectedSignCount, long newSignCount, DateTime usedUtc, CancellationToken cancellationToken);

    /// <param name="id">The passkey</param>
    /// <param name="label">The new, already checked label</param>
    /// <returns>False when no such passkey exists</returns>
    Task<bool> RenameAsync(Guid id, string label, CancellationToken cancellationToken);

    /// <summary>
    /// Removes one passkey and revokes every other active session, in one transaction (login design §4.5); the kept session loses its
    /// passkey proof, so lifting the locks needs a passkey again. Its rows of the recovery way (the wait of a passkey added there, an
    /// announced removal) go with it, so no reminder ever names a passkey that is gone. Unless the app is a way in
    /// (<see cref="Domain.Services.OwnDoor.AppIsWayIn"/>, read under the lock of the owner row), the removal is refused when no other
    /// passkey trusted at <paramref name="removedUtc"/> would be left; while the sign-in is being moved to another app it is always refused.
    /// </summary>
    /// <param name="id">The passkey</param>
    /// <param name="removedUtc">The moment, also the revocation time of the other sessions</param>
    /// <param name="keptSessionId">The session that asked for the removal; it stays</param>
    /// <param name="readCredentialVersion">The credential version of the owner row the request read</param>
    /// <returns>Nothing is revoked unless <see cref="PasskeyRemoval.Removed"/></returns>
    Task<PasskeyRemoval> RemoveAsync(
        Guid id, DateTime removedUtc, Guid keptSessionId, long readCredentialVersion, CancellationToken cancellationToken);
}
