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
/// Stores the second factor of the owner. Accepting a step and using a recovery code are single conditional updates; enabling, disabling
/// and replacing run in one transaction that updates the owner row first, so they hold its row lock (the same lock a new session takes)
/// until the commit. Enabling, disabling and new recovery codes are written only for an active acting session and the read version
/// (<see cref="ActingSessionLock"/>) and raise the credential version of the owner; new recovery codes end no session. Every one of
/// these writes, and the use of a recovery code, carries <see cref="OwnDoor.OpenRow"/> on that row, so nothing is written once the own
/// door is closed.
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class OwnerSecondFactorRepository(AuditusDbContext context) : IOwnerSecondFactorRepository
{
    public async Task<bool> TryAcceptTotpStepAsync(long step, CancellationToken cancellationToken) =>
        await context.OwnerAccounts
            .Where(owner => owner.Id == SingleRowIds.OwnerAccount
                && owner.TotpEnrolledUtc != null
                && (owner.TotpLastStep == null || owner.TotpLastStep < step))
            .Where(OwnDoor.OpenRow)
            .ExecuteUpdateAsync(setters => setters.SetProperty(owner => owner.TotpLastStep, step), cancellationToken) == 1;

    public async Task<bool> EnableTotpAsync(
        string protectedSecret,
        long confirmedStep,
        DateTime enrolledUtc,
        IReadOnlyList<OwnerRecoveryCode> recoveryCodes,
        Guid keptSessionId,
        long readCredentialVersion,
        CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        if (!await context.LockForActingSessionAsync(keptSessionId, readCredentialVersion, enrolledUtc, cancellationToken))
        {
            return false;
        }

        var changed = await context.OwnerAccounts
            .Where(owner => owner.Id == SingleRowIds.OwnerAccount)
            .Where(OwnDoor.OpenRow)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(owner => owner.ProtectedTotpSecret, protectedSecret)
                    .SetProperty(owner => owner.TotpLastStep, confirmedStep)
                    .SetProperty(owner => owner.TotpEnrolledUtc, enrolledUtc)
                    .SetProperty(owner => owner.CredentialVersion, owner => owner.CredentialVersion + 1),
                cancellationToken);
        if (changed != 1)
        {
            return false;
        }

        await WriteRecoveryCodesAsync(recoveryCodes, cancellationToken);
        await RevokeOthersAsync(enrolledUtc, keptSessionId, cancellationToken);
        await context.VoidWaitingAppLinkCodesAsync(cancellationToken);
        await context.OwnerSessions
            .Where(session => session.Id == keptSessionId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.AuthMethod, OwnerAuthMethod.PasswordTotp), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<bool> DisableTotpAsync(
        DateTime disabledUtc, Guid keptSessionId, long readCredentialVersion, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        if (!await context.LockForActingSessionAsync(keptSessionId, readCredentialVersion, disabledUtc, cancellationToken))
        {
            return false;
        }

        var changed = await context.OwnerAccounts
            .Where(owner => owner.Id == SingleRowIds.OwnerAccount && owner.TotpEnrolledUtc != null)
            .Where(OwnDoor.OpenRow)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(owner => owner.ProtectedTotpSecret, (string?)null)
                    .SetProperty(owner => owner.TotpLastStep, (long?)null)
                    .SetProperty(owner => owner.TotpEnrolledUtc, (DateTime?)null)
                    .SetProperty(owner => owner.CredentialVersion, owner => owner.CredentialVersion + 1),
                cancellationToken);
        if (changed != 1)
        {
            return false;
        }

        await context.OwnerRecoveryCodes.ExecuteDeleteAsync(cancellationToken);
        await RevokeOthersAsync(disabledUtc, keptSessionId, cancellationToken);
        await context.VoidWaitingAppLinkCodesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<bool> ReplaceRecoveryCodesAsync(
        IReadOnlyList<OwnerRecoveryCode> recoveryCodes,
        bool requireTotp,
        Guid actingSessionId,
        long readCredentialVersion,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        if (!await context.LockForActingSessionAsync(actingSessionId, readCredentialVersion, nowUtc, cancellationToken))
        {
            return false;
        }

        var locked = await context.OwnerAccounts
            .Where(owner => owner.Id == SingleRowIds.OwnerAccount && (!requireTotp || owner.TotpEnrolledUtc != null))
            .Where(OwnDoor.OpenRow)
            .ExecuteUpdateAsync(setters => setters.SetProperty(owner => owner.CredentialVersion, owner => owner.CredentialVersion + 1), cancellationToken);
        if (locked != 1)
        {
            return false;
        }

        await WriteRecoveryCodesAsync(recoveryCodes, cancellationToken);
        await context.VoidWaitingAppLinkCodesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<IReadOnlyList<OwnerRecoveryCode>> ListUnusedRecoveryCodesAsync(CancellationToken cancellationToken) =>
        await context.OwnerRecoveryCodes.AsNoTracking().Where(code => code.UsedUtc == null).ToListAsync(cancellationToken);

    public async Task<bool> TryUseRecoveryCodeAsync(Guid id, DateTime usedUtc, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var locked = await context.OwnerAccounts
            .Where(owner => owner.Id == SingleRowIds.OwnerAccount)
            .Where(OwnDoor.OpenRow)
            .ExecuteUpdateAsync(setters => setters.SetProperty(owner => owner.CredentialVersion, owner => owner.CredentialVersion), cancellationToken);
        if (locked != 1)
        {
            return false;
        }

        var used = await context.OwnerRecoveryCodes
            .Where(code => code.Id == id && code.UsedUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(code => code.UsedUtc, usedUtc), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return used == 1;
    }

    private async Task WriteRecoveryCodesAsync(IReadOnlyList<OwnerRecoveryCode> recoveryCodes, CancellationToken cancellationToken)
    {
        await context.OwnerRecoveryCodes.ExecuteDeleteAsync(cancellationToken);
        context.OwnerRecoveryCodes.AddRange(recoveryCodes);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            foreach (var code in recoveryCodes)
            {
                context.Entry(code).State = EntityState.Detached;
            }
        }
    }

    private Task<int> RevokeOthersAsync(DateTime revokedUtc, Guid keptSessionId, CancellationToken cancellationToken) =>
        context.OwnerSessions
            .Where(session => session.Id != keptSessionId && session.RevokedUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.RevokedUtc, revokedUtc), cancellationToken);
}
