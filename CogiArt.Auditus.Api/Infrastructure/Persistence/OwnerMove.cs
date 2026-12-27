// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Infrastructure.Repositories;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.AppLink.SignIn.Emergency;
using CogiArt.Common.Api.Mcp;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Auditus.Api.Infrastructure.Persistence;

/// <summary>
/// Moves the sign-in to another app and back, each step in one transaction that first locks the owner row and then reads it again, so a
/// password change or a sign-in on its way either commits before or sees the new state and writes nothing. A used number is kept in
/// <c>owner_move_used</c>, outside the owner row. Without an owner row there is nothing to lock: then the lock of the server scripts and
/// the primary key of that table keep two runs apart. The other app is asked before the transaction, so no answer is awaited under the
/// lock. Taking the sign-in back locks the MCP token table before the owner row, like <see cref="OwnerReset"/>, because removing the owner
/// removes the tokens. Every step that changed something writes one row to the sign-in log in its transaction; the alert to the owner is sent
/// from that row later, so an alert that fails stops nothing. The hand-over at the start also removes the passkeys that waited
/// (<see cref="RestoredState"/>) and every announced change; its row of the log then carries the moment, so the alert says so.
/// </summary>
/// <param name="context">The database of the installation</param>
public sealed class OwnerMove(AuditusDbContext context) : IOwnerMove
{
    public async Task<OwnerMoveState> ReadStateAsync(CancellationToken cancellationToken)
    {
        var owner = await FindOwnerAsync(cancellationToken);
        var phase = owner?.OwnDoorMark switch
        {
            null => OwnerMovePhase.None,
            OwnDoorMarks.MoveRunning => OwnerMovePhase.Running,
            OwnDoorMarks.AtHouse => OwnerMovePhase.Moved,
            _ => OwnerMovePhase.Unknown,
        };
        return new OwnerMoveState(phase, phase is OwnerMovePhase.Running or OwnerMovePhase.Moved ? owner!.MoveNumber : null);
    }

    public Task<bool> IsUsedAsync(Guid number, CancellationToken cancellationToken) =>
        context.OwnerMovesUsed.AnyAsync(used => used.Number == number, cancellationToken);

    public async Task<OwnerMoveBeginning> BeginAsync(
        OwnerMoveConditions conditions, SignInHandOverCheck check, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var readiness = await check.CheckAsync(cancellationToken);
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var owner = await LockOwnerAsync(cancellationToken);
        if (owner is not null && OwnDoor.IsMoving(owner))
        {
            return new OwnerMoveBeginning(owner.MoveNumber, null);
        }

        if (await FindRefusalAsync(owner, conditions, readiness, nowUtc, cancellationToken) is { } refusal)
        {
            return new OwnerMoveBeginning(null, refusal);
        }

        var number = Guid.NewGuid();
        await context.OwnerAccounts.ExecuteUpdateAsync(
            setters => setters
                .SetProperty(row => row.OwnDoorMark, OwnDoorMarks.MoveRunning)
                .SetProperty(row => row.MoveNumber, number)
                .SetProperty(row => row.CredentialVersion, row => row.CredentialVersion + 1),
            cancellationToken);
        await context.VoidWaitingAppLinkCodesAsync(cancellationToken);
        await context.OwnerSessions
            .Where(session => session.RevokedUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.RevokedUtc, nowUtc), cancellationToken);
        await LogAsync(SignInEventKind.SignInMoveBegun, nowUtc, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new OwnerMoveBeginning(number, null);
    }

    public async Task<RunningOwnerMove?> ReadRunningAsync(CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var owner = await LockOwnerAsync(cancellationToken);
        if (owner is null || !OwnDoor.IsMoving(owner) || owner.MoveNumber is not { } number)
        {
            return null;
        }

        var codes = await context.OwnerRecoveryCodes.AsNoTracking()
            .OrderBy(code => code.CreatedUtc).ThenBy(code => code.Id)
            .ToListAsync(cancellationToken);
        return new RunningOwnerMove(number, owner, codes);
    }

    public async Task<OwnerMoveHandOver> CommitAsync(
        Guid number, MoveMarker marker, SignInHandOverCheck check, DateTime nowUtc, CancellationToken cancellationToken) =>
        await HandOverAsync(
            number,
            owner => OwnDoor.IsMoving(owner) && owner.MoveNumber == number && marker.Number == number,
            await check.CheckAsync(cancellationToken),
            SignInEventKind.SignInHandedOver,
            nowUtc,
            cancellationToken);

    public Task<OwnerMoveHandOver> CatchUpAsync(
        Guid number, SignInHandOverCheck check, DateTime nowUtc, CancellationToken cancellationToken) =>
        HandOverAsync(
            number,
            owner => OwnDoor.IsOpen(owner) || (OwnDoor.IsMoving(owner) && owner.MoveNumber == number),
            check.AcceptsEmergencyLink ? SignInHandOverReadiness.Ready : SignInHandOverReadiness.NoEmergencyLink,
            SignInEventKind.SignInHandedOverAtStart,
            nowUtc,
            cancellationToken);

    public async Task<bool> AbortAsync(Guid number, bool markerPresent, DateTime nowUtc, CancellationToken cancellationToken)
    {
        if (markerPresent)
        {
            return false;
        }

        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var owner = await LockOwnerAsync(cancellationToken);
        if (owner is null || OwnDoor.IsOpen(owner))
        {
            return true;
        }

        if (!OwnDoor.IsMoving(owner) || owner.MoveNumber != number)
        {
            return false;
        }

        await UseUpAsync(number, OwnerMoveEnd.Aborted, nowUtc, cancellationToken);
        await context.OwnerAccounts.ExecuteUpdateAsync(
            setters => setters
                .SetProperty(row => row.OwnDoorMark, (string?)null)
                .SetProperty(row => row.MoveNumber, (Guid?)null)
                .SetProperty(row => row.CredentialVersion, row => row.CredentialVersion + 1),
            cancellationToken);
        await context.VoidWaitingAppLinkCodesAsync(cancellationToken);
        await LogAsync(SignInEventKind.SignInMoveAborted, nowUtc, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<OwnerMoveBack> TakeBackAsync(
        MoveMarker marker, Func<bool> deleteSetupCode, DateTime nowUtc, CancellationToken cancellationToken)
    {
        if (marker.State == MoveMarkerState.Invalid)
        {
            return OwnerMoveBack.MarkerUnreadable;
        }

        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.Database.ExecuteSqlRawAsync(McpTables.LockSql, cancellationToken);
        var owner = await LockOwnerAsync(cancellationToken);
        if (owner is null || OwnDoor.IsOpen(owner))
        {
            if (marker.State == MoveMarkerState.Absent)
            {
                return OwnerMoveBack.NothingToTakeBack;
            }

            if (marker.Number is { } named && await IsUsedAsync(named, cancellationToken))
            {
                return OwnerMoveBack.DoneBefore;
            }
        }

        if (!deleteSetupCode())
        {
            return OwnerMoveBack.SetupCodeKept;
        }

        foreach (var number in new[] { owner?.MoveNumber, marker.Number }.OfType<Guid>())
        {
            await UseUpAsync(number, OwnerMoveEnd.MovedBack, nowUtc, cancellationToken);
        }

        await context.Set<AppLinkSource>().ExecuteDeleteAsync(cancellationToken);
        await context.Set<SharedAiSelection>().ExecuteDeleteAsync(cancellationToken);
        await context.Set<SignInDerivedSession>().ExecuteDeleteAsync(cancellationToken);
        await context.Set<SignInPendingSignOff>().ExecuteDeleteAsync(cancellationToken);
        await context.EndEmergencyLinksAsync(nowUtc, cancellationToken);
        await context.OwnerAccounts.ExecuteDeleteAsync(cancellationToken);
        await context.AuthThrottles.ExecuteDeleteAsync(cancellationToken);
        await context.VoidWaitingAppLinkCodesAsync(cancellationToken);
        await LogAsync(SignInEventKind.SignInTakenBack, nowUtc, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return OwnerMoveBack.Done;
    }

    private async Task<OwnerMoveHandOver> HandOverAsync(
        Guid number,
        Func<OwnerAccount, bool> isThisMove,
        SignInHandOverReadiness readiness,
        SignInEventKind logged,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var owner = await LockOwnerAsync(cancellationToken);
        if (owner is null)
        {
            return OwnerMoveHandOver.NotThisMove;
        }

        if (owner.OwnDoorMark == OwnDoorMarks.AtHouse && owner.MoveNumber == number)
        {
            return OwnerMoveHandOver.Done;
        }

        if (!isThisMove(owner) || await IsUsedAsync(number, cancellationToken))
        {
            return OwnerMoveHandOver.NotThisMove;
        }

        if (readiness != SignInHandOverReadiness.Ready)
        {
            return readiness == SignInHandOverReadiness.NoEmergencyLink
                ? OwnerMoveHandOver.NoEmergencyLink
                : OwnerMoveHandOver.HouseNotConfirmed;
        }

        await context.OwnerAccounts.ExecuteUpdateAsync(
            setters => setters
                .SetProperty(row => row.PasswordHash, string.Empty)
                .SetProperty(row => row.ProtectedTotpSecret, (string?)null)
                .SetProperty(row => row.TotpLastStep, (long?)null)
                .SetProperty(row => row.TotpEnrolledUtc, (DateTime?)null)
                .SetProperty(row => row.OwnDoorMark, OwnDoorMarks.AtHouse)
                .SetProperty(row => row.MoveNumber, number)
                .SetProperty(row => row.CredentialVersion, row => row.CredentialVersion + 1),
            cancellationToken);
        await context.OwnerRecoveryCodes.ExecuteDeleteAsync(cancellationToken);
        await context.EndEmergencyLinksAsync(nowUtc, cancellationToken);
        await context.OwnerSessions
            .Where(session => session.RevokedUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.RevokedUtc, nowUtc), cancellationToken);
        await context.VoidWaitingAppLinkCodesAsync(cancellationToken);
        var removed = logged == SignInEventKind.SignInHandedOverAtStart && await EndWhatWaitedAsync(nowUtc, cancellationToken);
        await LogAsync(logged, nowUtc, cancellationToken, removed ? nowUtc : null);
        await transaction.CommitAsync(cancellationToken);
        return OwnerMoveHandOver.Done;
    }

    // Only for the start: the database may come from a backup. The command refuses to begin while anything waits.
    private async Task<bool> EndWhatWaitedAsync(DateTime nowUtc, CancellationToken cancellationToken)
    {
        var stateUtc = await context.ReadStateUtcAsync(nowUtc, cancellationToken);
        var passkeys = await context.PasskeysWaitingAt(stateUtc).ExecuteDeleteAsync(cancellationToken);
        var changes = await context.PendingSecurityChanges
            .Where(PendingSecurityChange.OpenAt(stateUtc))
            .CountAsync(change => change.Kind != SignInEventKind.PasskeyAdded, cancellationToken);
        await context.PendingSecurityChanges.ExecuteDeleteAsync(cancellationToken);
        return passkeys + changes > 0;
    }

    private async Task<OwnerMoveRefusal?> FindRefusalAsync(
        OwnerAccount? owner,
        OwnerMoveConditions conditions,
        SignInHandOverReadiness readiness,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        if (owner is null)
        {
            return OwnerMoveRefusal.NoOwner;
        }

        if (!OwnDoor.IsOpen(owner))
        {
            return OwnerMoveRefusal.DoorClosed;
        }

        if (conditions.MarkerPresent)
        {
            return OwnerMoveRefusal.MarkerPresent;
        }

        if (await context.Set<EmergencyLink>().AnyAsync(
            link => link.InvalidatedUtc == null && link.UsedUtc == null && link.ExpiresUtc > nowUtc, cancellationToken))
        {
            return OwnerMoveRefusal.EmergencyLinkOpen;
        }

        if (await context.PendingSecurityChanges.AnyAsync(PendingSecurityChange.OpenAt(nowUtc), cancellationToken))
        {
            return OwnerMoveRefusal.ChangeAnnounced;
        }

        if (await context.OwnerPasskeys.AnyAsync(passkey => passkey.UntrustedUntilUtc > nowUtc, cancellationToken))
        {
            return OwnerMoveRefusal.PasskeyWaiting;
        }

        if (await context.OwnerSessions.Where(OwnerSession.ActiveAt(nowUtc)).AnyAsync(session => session.RecoveryRestricted, cancellationToken))
        {
            return OwnerMoveRefusal.RecoverySessionActive;
        }

        if (conditions.AuthenticatorRequired && !owner.HasTotp)
        {
            return OwnerMoveRefusal.AuthenticatorMissing;
        }

        return readiness switch
        {
            SignInHandOverReadiness.Ready => null,
            SignInHandOverReadiness.NoEmergencyLink => OwnerMoveRefusal.NoEmergencyLink,
            _ => OwnerMoveRefusal.NotConnected,
        };
    }

    private async Task<OwnerAccount?> LockOwnerAsync(CancellationToken cancellationToken)
    {
        await context.Database
            .SqlQueryRaw<long>(OwnerSessionCheckConstraints.OwnerCredentialVersionLockSql, SingleRowIds.OwnerAccount)
            .ToListAsync(cancellationToken);
        return await FindOwnerAsync(cancellationToken);
    }

    private Task<OwnerAccount?> FindOwnerAsync(CancellationToken cancellationToken) =>
        context.OwnerAccounts.AsNoTracking().FirstOrDefaultAsync(owner => owner.Id == SingleRowIds.OwnerAccount, cancellationToken);

    private Task LogAsync(SignInEventKind kind, DateTime nowUtc, CancellationToken cancellationToken, DateTime? removedUtc = null)
    {
        context.SignInEvents.Add(new SignInEvent
        {
            Id = Guid.NewGuid(),
            OccurredUtc = nowUtc,
            Kind = kind,
            Outcome = SignInEventOutcome.Succeeded,
            DevicePlatform = DevicePlatform.Unknown,
            DeviceBrowser = DeviceBrowser.Other,
            EffectiveUtc = removedUtc,
        });
        return context.SaveChangesAsync(cancellationToken);
    }

    private Task UseUpAsync(Guid number, OwnerMoveEnd reason, DateTime nowUtc, CancellationToken cancellationToken) =>
        context.Database.ExecuteSqlAsync(
            $"INSERT INTO owner_move_used (number, used_utc, reason) VALUES ({number}, {nowUtc}, {(short)reason}) ON CONFLICT (number) DO NOTHING",
            cancellationToken);
}
