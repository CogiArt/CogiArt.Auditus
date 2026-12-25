// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Linq.Expressions;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Common.Api.AppLink.SignIn.Emergency;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Auditus.Api.Infrastructure.Repositories;

/// <summary>
/// Stores the server-side owner sessions. A new session is added in one transaction that first locks the owner row
/// (<see cref="OwnerSessionCheckConstraints.OwnerCredentialVersionLockSql"/>) and re-reads the credential version: every change that ends
/// sign-ins raises that number under the same row lock and revokes the sessions it ends in the same transaction (new recovery codes end none), so a sign-in that read the earlier
/// number either commits before the change (and is revoked by it) or sees the new number and adds nothing. Under the same lock a
/// session that no passkey signed in is added, and renewed by a proof other than a passkey, only while the own door is open
/// (<see cref="OwnDoor"/>), and no own one at all is added while the sign-in is being moved to another app. The session of the cookie a sign-in came with is revoked first in
/// the same transaction. Over the limit, the longest unused sessions are revoked in the
/// same transaction; a session restricted to the recovery way only ever pushes out restricted sessions, and is refused (nothing written)
/// when every place is taken by unrestricted ones, so repeated sign-ins on the recovery way never sign the owner's own devices out.
/// A derived session (<see cref="OwnerAuthMethod.House"/>) comes in through <see cref="AddDerivedAsync"/> only and
/// only ever pushes out derived ones; it and the session of an emergency link open only once the sign-in was handed over
/// (<see cref="OwnDoor.HandedOverRow"/>), read under the same lock. The session of an emergency link (<see cref="OwnerAuthMethod.EmergencyLink"/>) comes in through
/// <see cref="AddEmergencyAsync"/> only, takes no place of the limit, is never pushed out, never renewed and ended early only by
/// <see cref="RevokeEmergencyAsync"/>, by its id or with every session; a new own session ends every emergency link and its session.
/// A lookup by hash returns only a session active by <see cref="OwnerSession.ActiveAt"/>. Revocations write the time
/// once; only <see cref="DeleteEndedBeforeAsync"/> deletes rows. <see cref="RevokeAllAsync"/> locks the owner row, raises the credential
/// version, revokes and ends the emergency links in one transaction.
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class OwnerSessionRepository(AuditusDbContext context) : IOwnerSessionRepository
{
    public async Task<bool> AddAsync(
        OwnerSession session, long verifiedCredentialVersion, int maxActive, Guid? replacedSessionId, CancellationToken cancellationToken)
    {
        if (session.AuthMethod is OwnerAuthMethod.House or OwnerAuthMethod.EmergencyLink)
        {
            throw new ArgumentException("A derived session is opened with AddDerivedAsync.", nameof(session));
        }

        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        if (!await LockOwnerAtVersionAsync(session.OwnerId, verifiedCredentialVersion, cancellationToken))
        {
            return false;
        }

        var owner = await context.OwnerAccounts.AsNoTracking().SingleAsync(row => row.Id == session.OwnerId, cancellationToken);
        if (!OwnDoor.AllowsNewSession(owner, session.AuthMethod))
        {
            return false;
        }

        var now = session.CreatedUtc;
        if (replacedSessionId is { } replaced)
        {
            await context.OwnerSessions
                .Where(OwnerSession.ActiveAt(now))
                .Where(active => active.Id == replaced)
                .ExecuteUpdateAsync(setters => setters.SetProperty(active => active.RevokedUtc, now), cancellationToken);
        }

        if (!await MakeRoomAsync(session, maxActive, cancellationToken))
        {
            return false;
        }

        await context.EndEmergencyLinksAsync(now, cancellationToken);
        await context.OwnerSessions
            .Where(row => row.AuthMethod == OwnerAuthMethod.EmergencyLink && row.RevokedUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.RevokedUtc, now), cancellationToken);
        await StoreAsync(session, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<bool> AddEmergencyAsync(OwnerSession session, long verifiedCredentialVersion, CancellationToken cancellationToken)
    {
        if (session.AuthMethod != OwnerAuthMethod.EmergencyLink || !session.RecoveryRestricted)
        {
            throw new ArgumentException("The session of an emergency link is a restricted one of its own method.", nameof(session));
        }

        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        if (!await LockHandedOverOwnerAsync(session.OwnerId, verifiedCredentialVersion, cancellationToken))
        {
            return false;
        }

        await StoreAsync(session, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task RevokeEmergencyAsync(Guid id, DateTime revokedUtc, CancellationToken cancellationToken) =>
        await context.OwnerSessions
            .Where(session => session.Id == id && session.AuthMethod == OwnerAuthMethod.EmergencyLink && session.RevokedUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.RevokedUtc, revokedUtc), cancellationToken);

    public Task<bool> IsEmergencyAsync(Guid id, CancellationToken cancellationToken) =>
        context.OwnerSessions.AnyAsync(
            session => session.Id == id && session.AuthMethod == OwnerAuthMethod.EmergencyLink, cancellationToken);

    public async Task<bool> AddDerivedAsync(
        OwnerSession session, long verifiedCredentialVersion, int maxActive, CancellationToken cancellationToken)
    {
        if (session.AuthMethod != OwnerAuthMethod.House)
        {
            throw new ArgumentException("An own session is opened with AddAsync.", nameof(session));
        }

        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        if (!await LockHandedOverOwnerAsync(session.OwnerId, verifiedCredentialVersion, cancellationToken)
            || !await MakeRoomAsync(session, maxActive, cancellationToken))
        {
            return false;
        }

        await StoreAsync(session, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public Task<OwnerSession?> FindActiveByHashAsync(string tokenHash, DateTime nowUtc, CancellationToken cancellationToken) =>
        context.OwnerSessions.AsNoTracking()
            .Where(OwnerSession.ActiveAt(nowUtc))
            .FirstOrDefaultAsync(session => session.TokenHash == tokenHash, cancellationToken);

    public async Task TouchAsync(Guid id, DateTime seenUtc, DateTime idleExpiresUtc, DateTime seenBeforeUtc, CancellationToken cancellationToken) =>
        await context.OwnerSessions
            .Where(session => session.Id == id && session.RevokedUtc == null && session.LastSeenUtc < seenBeforeUtc)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(session => session.LastSeenUtc, seenUtc)
                    .SetProperty(session => session.IdleExpiresUtc, idleExpiresUtc),
                cancellationToken);

    public async Task<IReadOnlyList<OwnerSession>> ListActiveAsync(DateTime nowUtc, CancellationToken cancellationToken) =>
        await context.OwnerSessions.AsNoTracking()
            .Where(OwnerSession.ActiveAt(nowUtc))
            .OrderByDescending(session => session.LastSeenUtc)
            .ThenBy(session => session.Id)
            .ToListAsync(cancellationToken);

    public async Task<bool> RevokeAsync(Guid id, DateTime revokedUtc, CancellationToken cancellationToken) =>
        await EndAsync(session => session.Id == id, revokedUtc, cancellationToken) == 1;

    public Task<bool> IsActiveAsync(Guid id, DateTime nowUtc, CancellationToken cancellationToken) =>
        context.OwnerSessions.Where(OwnerSession.ActiveAt(nowUtc)).AnyAsync(session => session.Id == id, cancellationToken);

    public async Task<bool> RevokeDerivedAsync(Guid id, DateTime revokedUtc, CancellationToken cancellationToken) =>
        await EndAsync(session => session.Id == id && session.AuthMethod == OwnerAuthMethod.House, revokedUtc, cancellationToken) == 1;

    public Task<int> EndDerivedOpenedUntilAsync(DateTime untilUtc, DateTime endedUtc, CancellationToken cancellationToken) =>
        EndAsync(
            session => session.AuthMethod == OwnerAuthMethod.House
                && session.CreatedUtc <= untilUtc
                && !context.Set<EmergencyLink>().Any(link => link.SessionId == session.Id),
            endedUtc,
            cancellationToken);

    public Task<int> EndOwnOpenedUntilAsync(DateTime untilUtc, DateTime endedUtc, CancellationToken cancellationToken) =>
        EndAsync(
            session => session.AuthMethod != OwnerAuthMethod.House
                && session.AuthMethod != OwnerAuthMethod.EmergencyLink
                && session.CreatedUtc <= untilUtc
                && !context.Set<EmergencyLink>().Any(link => link.SessionId == session.Id),
            endedUtc,
            cancellationToken);

    public async Task<bool> RenewAuthenticationAsync(Guid id, DateTime authenticatedUtc, bool byPasskey, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        if (!byPasskey)
        {
            await context.Database
                .SqlQueryRaw<long>(OwnerSessionCheckConstraints.OwnerCredentialVersionLockSql, SingleRowIds.OwnerAccount)
                .ToListAsync(cancellationToken);
            if (!await IsOwnDoorOpenAsync(cancellationToken))
            {
                return false;
            }
        }

        var renewed = await context.OwnerSessions
            .Where(OwnerSession.ActiveAt(authenticatedUtc))
            .Where(session => session.Id == id && session.AuthMethod != OwnerAuthMethod.EmergencyLink)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(session => session.AuthenticatedUtc, authenticatedUtc)
                    .SetProperty(session => session.PasskeyVerifiedUtc, session => byPasskey ? authenticatedUtc : session.PasskeyVerifiedUtc),
                cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return renewed == 1;
    }

    public async Task<bool> ConfirmByHouseAsync(Guid id, DateTime authenticatedUtc, CancellationToken cancellationToken) =>
        await context.OwnerSessions
            .Where(OwnerSession.ActiveAt(authenticatedUtc))
            .Where(session => session.Id == id && !session.RecoveryRestricted)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(session => session.AuthenticatedUtc, authenticatedUtc), cancellationToken) == 1;

    public async Task<int> RevokeAllAsync(DateTime revokedUtc, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.Database
            .SqlQueryRaw<long>(OwnerSessionCheckConstraints.OwnerCredentialVersionLockSql, SingleRowIds.OwnerAccount)
            .ToListAsync(cancellationToken);
        await context.OwnerAccounts
            .Where(owner => owner.Id == SingleRowIds.OwnerAccount)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(owner => owner.CredentialVersion, owner => owner.CredentialVersion + 1), cancellationToken);
        await context.VoidWaitingAppLinkCodesAsync(cancellationToken);
        await context.EndEmergencyLinksAsync(revokedUtc, cancellationToken);
        var ended = await context.OwnerSessions
            .Where(session => session.RevokedUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.RevokedUtc, revokedUtc), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ended;
    }

    public Task<int> DeleteEndedBeforeAsync(DateTime cutoffUtc, CancellationToken cancellationToken) =>
        context.OwnerSessions
            .Where(session => session.RevokedUtc < cutoffUtc || session.IdleExpiresUtc < cutoffUtc || session.AbsoluteExpiresUtc < cutoffUtc)
            .ExecuteDeleteAsync(cancellationToken);

    private async Task<int> EndAsync(
        Expression<Func<OwnerSession, bool>> which, DateTime endedUtc, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.Database
            .SqlQueryRaw<long>(OwnerSessionCheckConstraints.OwnerCredentialVersionLockSql, SingleRowIds.OwnerAccount)
            .ToListAsync(cancellationToken);
        var ended = await context.OwnerSessions
            .Where(OwnerSession.ActiveAt(endedUtc))
            .Where(which)
            .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.RevokedUtc, endedUtc), cancellationToken);
        if (ended > 0)
        {
            await context.VoidWaitingAppLinkCodesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return ended;
    }

    private async Task<bool> LockOwnerAtVersionAsync(int ownerId, long verifiedCredentialVersion, CancellationToken cancellationToken)
    {
        var storedVersions = await context.Database
            .SqlQueryRaw<long>(OwnerSessionCheckConstraints.OwnerCredentialVersionLockSql, ownerId)
            .ToListAsync(cancellationToken);
        return storedVersions.Count == 1 && storedVersions[0] == verifiedCredentialVersion;
    }

    // Read after the row lock: the steps that move the sign-in take the same lock, so none slips between this answer and the insert.
    private async Task<bool> LockHandedOverOwnerAsync(int ownerId, long verifiedCredentialVersion, CancellationToken cancellationToken) =>
        await LockOwnerAtVersionAsync(ownerId, verifiedCredentialVersion, cancellationToken)
        && await context.OwnerAccounts.Where(OwnDoor.HandedOverRow).AnyAsync(owner => owner.Id == ownerId, cancellationToken);

    private async Task<bool> MakeRoomAsync(OwnerSession session, int maxActive, CancellationToken cancellationToken)
    {
        var now = session.CreatedUtc;
        var active = await context.OwnerSessions
            .Where(OwnerSession.ActiveAt(now))
            .Where(row => row.AuthMethod != OwnerAuthMethod.EmergencyLink)
            .OrderBy(row => row.LastSeenUtc)
            .ThenBy(row => row.CreatedUtc)
            .Select(row => new { row.Id, row.RecoveryRestricted, row.AuthMethod })
            .ToListAsync(cancellationToken);
        var surplus = active.Count - (maxActive - 1);
        if (surplus <= 0)
        {
            return true;
        }

        var evicted = active
            .Where(row => !session.RecoveryRestricted || row.RecoveryRestricted)
            .Where(row => session.AuthMethod != OwnerAuthMethod.House || row.AuthMethod == OwnerAuthMethod.House)
            .Take(surplus)
            .Select(row => row.Id)
            .ToList();
        if (evicted.Count < surplus)
        {
            return false;
        }

        await context.OwnerSessions
            .Where(row => evicted.Contains(row.Id))
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.RevokedUtc, now), cancellationToken);
        return true;
    }

    private async Task StoreAsync(OwnerSession session, CancellationToken cancellationToken)
    {
        context.OwnerSessions.Add(session);
        await context.SaveChangesAsync(cancellationToken);
        context.Entry(session).State = EntityState.Detached;
    }

    private Task<bool> IsOwnDoorOpenAsync(CancellationToken cancellationToken) =>
        context.OwnerAccounts.AnyAsync(OwnDoor.OpenRow, cancellationToken);
}
