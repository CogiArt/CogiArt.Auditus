// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using Npgsql;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Stores the display preferences of one owner. Each save updates only its own column; without a row it inserts one, and an insert
/// that loses a race against another insert is repeated once as an update.
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class OwnerPreferenceRepository(DistillDbContext context) : IOwnerPreferenceRepository
{
    public Task<OwnerPreference?> FindAsync(int ownerId, CancellationToken cancellationToken) =>
        context.OwnerPreferences.AsNoTracking().FirstOrDefaultAsync(preference => preference.OwnerId == ownerId, cancellationToken);

    public Task SaveThemeAsync(int ownerId, string theme, DateTime updatedUtc, CancellationToken cancellationToken) =>
        UpsertAsync(
            ownerId,
            setters => setters
                .SetProperty(preference => preference.Theme, theme)
                .SetProperty(preference => preference.UpdatedUtc, updatedUtc),
            new OwnerPreference { OwnerId = ownerId, Theme = theme, UpdatedUtc = updatedUtc },
            cancellationToken);

    public Task SaveUiLanguageAsync(int ownerId, string uiLanguage, DateTime updatedUtc, CancellationToken cancellationToken) =>
        UpsertAsync(
            ownerId,
            setters => setters
                .SetProperty(preference => preference.UiLanguage, uiLanguage)
                .SetProperty(preference => preference.UpdatedUtc, updatedUtc),
            new OwnerPreference { OwnerId = ownerId, UiLanguage = uiLanguage, UpdatedUtc = updatedUtc },
            cancellationToken);

    private async Task UpsertAsync(
        int ownerId,
        Action<UpdateSettersBuilder<OwnerPreference>> setters,
        OwnerPreference row,
        CancellationToken cancellationToken)
    {
        if (await UpdateAsync(ownerId, setters, cancellationToken))
        {
            return;
        }

        var entry = context.OwnerPreferences.Add(row);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            entry.State = EntityState.Detached;
            await UpdateAsync(ownerId, setters, cancellationToken);
        }
    }

    private async Task<bool> UpdateAsync(
        int ownerId,
        Action<UpdateSettersBuilder<OwnerPreference>> setters,
        CancellationToken cancellationToken) =>
        await context.OwnerPreferences
            .Where(preference => preference.OwnerId == ownerId)
            .ExecuteUpdateAsync(setters, cancellationToken) == 1;
}
