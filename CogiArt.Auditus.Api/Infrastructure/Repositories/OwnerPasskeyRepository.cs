// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Auditus.Api.Infrastructure.Repositories;

/// <summary>
/// Stores the owner's passkeys. A new passkey is added in one transaction that first locks the owner row
/// (<see cref="OwnerSessionCheckConstraints.OwnerRowLockSql"/>), so two registrations cannot pass the limit together and a reset that
/// removed the owner adds nothing; the registering session must still be active (a cancel of the recovery way that committed while the
/// request was on its way revoked it), and a known credential id is refused before the insert (and by the unique index). A passkey still
/// in its wait gets its waiting row in the same transaction. The use of a passkey is
/// one conditional update on its counter. A removal runs in one transaction that first locks the owner row and checks the acting session and the read version
/// (<see cref="ActingSessionLock"/>), then raises the credential version, deletes the row and revokes every other active session; a
/// removal that deletes nothing is rolled back.
/// While the sign-in is being moved to another app (<see cref="OwnDoor.IsMoving"/>, read under the same lock) nothing is added or removed.
/// Whether the last trusted passkey must stay is decided on the owner row read after that lock (<see cref="OwnDoor.AppIsWayIn"/>), so
/// an app removed or a door closed meanwhile counts, and two parallel removals never leave the internet mode without a second way in.
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class OwnerPasskeyRepository(AuditusDbContext context) : IOwnerPasskeyRepository
{
    public async Task<IReadOnlyList<OwnerPasskey>> ListAsync(CancellationToken cancellationToken) =>
        await context.OwnerPasskeys.AsNoTracking()
            .OrderBy(passkey => passkey.CreatedUtc)
            .ThenBy(passkey => passkey.Id)
            .ToListAsync(cancellationToken);

    public Task<OwnerPasskey?> FindByCredentialIdAsync(byte[] credentialId, CancellationToken cancellationToken) =>
        context.OwnerPasskeys.AsNoTracking().FirstOrDefaultAsync(passkey => passkey.CredentialId == credentialId, cancellationToken);

    public async Task<PasskeyResult> AddAsync(
        OwnerPasskey passkey, int maxPasskeys, Guid sessionId, long readCredentialVersion, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        if (!await context.LockForActingSessionAsync(sessionId, readCredentialVersion, passkey.CreatedUtc, cancellationToken))
        {
            return PasskeyResult.SessionEnded;
        }

        if (OwnDoor.IsMoving(await context.OwnerAccounts.AsNoTracking().SingleAsync(row => row.Id == SingleRowIds.OwnerAccount, cancellationToken)))
        {
            return PasskeyResult.MoveRunning;
        }

        if (await context.OwnerPasskeys.CountAsync(cancellationToken) >= maxPasskeys
            || await context.OwnerPasskeys.AnyAsync(known => known.CredentialId == passkey.CredentialId, cancellationToken))
        {
            return PasskeyResult.LimitReached;
        }

        context.OwnerPasskeys.Add(passkey);
        PendingSecurityChange? waiting = null;
        if (passkey.UntrustedUntilUtc is { } untrustedUntilUtc)
        {
            waiting = new PendingSecurityChange
            {
                Id = Guid.NewGuid(),
                OwnerId = passkey.OwnerId,
                Kind = SignInEventKind.PasskeyAdded,
                TargetId = passkey.Id,
                RequestedUtc = passkey.CreatedUtc,
                EffectiveUtc = untrustedUntilUtc,
            };
            context.PendingSecurityChanges.Add(waiting);
        }

        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        context.Entry(passkey).State = EntityState.Detached;
        if (waiting is not null)
        {
            context.Entry(waiting).State = EntityState.Detached;
        }

        return PasskeyResult.Done;
    }

    public async Task<bool> RecordUseAsync(
        Guid id, long expectedSignCount, long newSignCount, DateTime usedUtc, CancellationToken cancellationToken) =>
        await context.OwnerPasskeys
            .Where(passkey => passkey.Id == id && passkey.SignCount == expectedSignCount)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(passkey => passkey.SignCount, newSignCount)
                    .SetProperty(passkey => passkey.LastUsedUtc, usedUtc),
                cancellationToken) == 1;

    public async Task<bool> RenameAsync(Guid id, string label, CancellationToken cancellationToken) =>
        await context.OwnerPasskeys
            .Where(passkey => passkey.Id == id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(passkey => passkey.Label, label), cancellationToken) == 1;

    public async Task<PasskeyRemoval> RemoveAsync(
        Guid id, DateTime removedUtc, Guid keptSessionId, long readCredentialVersion, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        if (!await context.LockForActingSessionAsync(keptSessionId, readCredentialVersion, removedUtc, cancellationToken))
        {
            return PasskeyRemoval.SessionEnded;
        }

        await context.OwnerAccounts
            .Where(owner => owner.Id == SingleRowIds.OwnerAccount)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(owner => owner.CredentialVersion, owner => owner.CredentialVersion + 1), cancellationToken);
        var owner = await context.OwnerAccounts.AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == SingleRowIds.OwnerAccount, cancellationToken);
        if (owner is not null && OwnDoor.IsMoving(owner))
        {
            return PasskeyRemoval.MoveRunning;
        }

        if (!OwnDoor.AppIsWayIn(owner))
        {
            var othersTrusted = await context.OwnerPasskeys.AnyAsync(
                passkey => passkey.Id != id && (passkey.UntrustedUntilUtc == null || passkey.UntrustedUntilUtc <= removedUtc),
                cancellationToken);
            if (!othersTrusted)
            {
                return await context.OwnerPasskeys.AnyAsync(passkey => passkey.Id == id, cancellationToken)
                    ? PasskeyRemoval.LastWayIn
                    : PasskeyRemoval.NotFound;
            }
        }

        if (await context.OwnerPasskeys.Where(passkey => passkey.Id == id).ExecuteDeleteAsync(cancellationToken) != 1)
        {
            return PasskeyRemoval.NotFound;
        }

        await context.PendingSecurityChanges.Where(change => change.TargetId == id).ExecuteDeleteAsync(cancellationToken);
        await context.OwnerSessions
            .Where(session => session.Id != keptSessionId && session.RevokedUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.RevokedUtc, removedUtc), cancellationToken);
        await context.OwnerSessions
            .Where(session => session.Id == keptSessionId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.PasskeyVerifiedUtc, (DateTime?)null), cancellationToken);
        await context.VoidWaitingAppLinkCodesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return PasskeyRemoval.Removed;
    }
}
