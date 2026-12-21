// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CogiArt.Auditus.Api.Infrastructure.LinkedDevices;

/// <summary>
/// Stores the single <c>linked_device_key</c> row. An insert that loses a race against another insert answers false; the caller reads
/// the winner's value.
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class LinkedDeviceKeyRepository(AuditusDbContext context) : ILinkedDeviceKeyRepository
{
    public async Task<string?> FindProtectedKeyAsync(CancellationToken cancellationToken) =>
        (await context.LinkedDeviceKeys.AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == SingleRowIds.LinkedDeviceKey, cancellationToken))?.ProtectedKey;

    public async Task<bool> TryAddAsync(string protectedKey, DateTime createdUtc, CancellationToken cancellationToken)
    {
        var row = new LinkedDeviceKeyRow { Id = SingleRowIds.LinkedDeviceKey, ProtectedKey = protectedKey, CreatedUtc = createdUtc };
        context.LinkedDeviceKeys.Add(row);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            context.Entry(row).State = EntityState.Detached;
            return false;
        }
    }
}
