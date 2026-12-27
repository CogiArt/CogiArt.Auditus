// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Auditus.Api.Infrastructure.Repositories;

/// <summary>Stores the single row of the choice; every write is one statement or one transaction.</summary>
/// <param name="context">Database context of the current scope</param>
public sealed class SharedAiSelectionRepository(AuditusDbContext context) : ISharedAiSelectionRepository
{
    public Task<SharedAiSelection?> FindAsync(CancellationToken cancellationToken) =>
        context.Set<SharedAiSelection>().AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == SingleRowIds.SharedAiSelection, cancellationToken);

    public async Task ReplaceAsync(SharedAiSelection selection, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await RemoveAsync(cancellationToken);
        selection.Id = SingleRowIds.SharedAiSelection;
        selection.Stamp = Guid.NewGuid();
        context.Add(selection);
        await context.SaveChangesAsync(cancellationToken);
        context.Entry(selection).State = EntityState.Detached;
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<bool> TryUpdateAsync(SharedAiSelection selection, CancellationToken cancellationToken)
    {
        var read = selection.Stamp;
        return await context.Set<SharedAiSelection>()
            .Where(row => row.Id == SingleRowIds.SharedAiSelection && row.Stamp == read)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(row => row.ProviderName, selection.ProviderName)
                    .SetProperty(row => row.ModelName, selection.ModelName)
                    .SetProperty(row => row.ApiVersion, selection.ApiVersion)
                    .SetProperty(row => row.ProtectedApiKey, selection.ProtectedApiKey)
                    .SetProperty(row => row.Pause, selection.Pause)
                    .SetProperty(row => row.ChangedUtc, selection.ChangedUtc)
                    .SetProperty(row => row.ConfirmedUtc, selection.ConfirmedUtc)
                    .SetProperty(row => row.Stamp, Guid.NewGuid()),
                cancellationToken) == 1;
    }

    public async Task<bool> RemoveAsync(CancellationToken cancellationToken) =>
        await context.Set<SharedAiSelection>().ExecuteDeleteAsync(cancellationToken) > 0;
}
