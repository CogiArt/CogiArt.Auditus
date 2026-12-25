// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Auditus.Api.Infrastructure.Repositories;

/// <summary>
/// Stores the paired browser extensions. A lookup by hash returns only a device that is not revoked; a new device is added only while
/// fewer than the limit are active, and the count and the insert run in one transaction under <see cref="VaultTableLocks.DeviceSql"/>,
/// so two additions at the same moment cannot both pass the limit. A revocation writes the time once and keeps the row; only a revoked
/// row is deleted, on the owner's request; a rename writes the label only. The last use is written with a conditional update, at most
/// once per interval; the last seen extension version only when it changed.
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class VaultDeviceRepository(AuditusDbContext context) : IVaultDeviceRepository
{
    public async Task<bool> AddWithinLimitAsync(VaultDevice device, int maxActive, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.Database.ExecuteSqlRawAsync(VaultTableLocks.DeviceSql, cancellationToken);
        if (await context.VaultDevices.CountAsync(row => row.RevokedUtc == null, cancellationToken) >= maxActive)
        {
            return false;
        }

        context.VaultDevices.Add(device);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<bool> KeepIfOwnerUnchangedAsync(Guid id, long? readCredentialVersion, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var stored = await context.Database
            .SqlQueryRaw<long>(OwnerSessionCheckConstraints.OwnerCredentialVersionLockSql, SingleRowIds.OwnerAccount)
            .ToListAsync(cancellationToken);
        if (stored.Count == 1 ? stored[0] == readCredentialVersion : readCredentialVersion is null)
        {
            return true;
        }

        await context.VaultDevices.Where(row => row.Id == id).ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return false;
    }

    public Task<int> CountActiveAsync(CancellationToken cancellationToken) =>
        context.VaultDevices.CountAsync(row => row.RevokedUtc == null, cancellationToken);

    public Task<VaultDevice?> FindActiveByHashAsync(string tokenHash, CancellationToken cancellationToken) =>
        context.VaultDevices.AsNoTracking()
            .FirstOrDefaultAsync(row => row.TokenHash == tokenHash && row.RevokedUtc == null, cancellationToken);

    public async Task TouchLastUsedAsync(Guid id, DateTime usedUtc, DateTime touchedBeforeUtc, CancellationToken cancellationToken) =>
        await context.VaultDevices
            .Where(row => row.Id == id && (row.LastUsedUtc == null || row.LastUsedUtc < touchedBeforeUtc))
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.LastUsedUtc, usedUtc), cancellationToken);

    public async Task RecordExtensionVersionAsync(Guid id, string version, CancellationToken cancellationToken) =>
        await context.VaultDevices
            .Where(row => row.Id == id && row.ExtensionVersion != version)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.ExtensionVersion, version), cancellationToken);

    public async Task<IReadOnlyList<VaultDevice>> ListAsync(CancellationToken cancellationToken) =>
        await context.VaultDevices.AsNoTracking().OrderByDescending(row => row.CreatedUtc).ThenBy(row => row.Id).ToListAsync(cancellationToken);

    public async Task<bool> RenameAsync(Guid id, string label, CancellationToken cancellationToken) =>
        await context.VaultDevices
            .Where(row => row.Id == id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.Label, label), cancellationToken) == 1;

    public async Task<bool> RevokeAsync(Guid id, DateTime revokedUtc, CancellationToken cancellationToken)
    {
        var changed = await context.VaultDevices
            .Where(row => row.Id == id && row.RevokedUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.RevokedUtc, revokedUtc), cancellationToken);
        return changed == 1 || await context.VaultDevices.AnyAsync(row => row.Id == id, cancellationToken);
    }

    public async Task<RemoveVaultDeviceResult> RemoveRevokedAsync(Guid id, CancellationToken cancellationToken)
    {
        if (await context.VaultDevices.Where(row => row.Id == id && row.RevokedUtc != null).ExecuteDeleteAsync(cancellationToken) == 1)
        {
            return RemoveVaultDeviceResult.Removed;
        }

        return await context.VaultDevices.AnyAsync(row => row.Id == id, cancellationToken)
            ? RemoveVaultDeviceResult.StillActive
            : RemoveVaultDeviceResult.NotFound;
    }
}
