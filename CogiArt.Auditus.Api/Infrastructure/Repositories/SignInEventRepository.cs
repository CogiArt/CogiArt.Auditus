// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Auditus.Api.Infrastructure.Repositories;

/// <summary>
/// Stores the sign-in log. A row holds codes, the client address and times only. An added row is detached after the write, also when
/// the write fails, so a failed log write never rides along with a later save of the same scope. The list is the newest first (ties
/// by id, so pages do not overlap), the events that matter are filtered in the database and ordered the same way, the read for the security alerts the oldest first; the sweep removes the rows older than the retention time.
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class SignInEventRepository(AuditusDbContext context) : ISignInEventRepository
{
    public async Task AddAsync(SignInEvent entry, CancellationToken cancellationToken)
    {
        context.SignInEvents.Add(entry);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            context.Entry(entry).State = EntityState.Detached;
        }
    }

    public async Task<PagedList<SignInEvent>> ListAsync(int page, int pageSize, CancellationToken cancellationToken)
    {
        var total = await context.SignInEvents.CountAsync(cancellationToken);
        var items = await context.SignInEvents.AsNoTracking()
            .OrderByDescending(entry => entry.OccurredUtc)
            .ThenByDescending(entry => entry.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        return new PagedList<SignInEvent>(items, total, page, pageSize);
    }

    public async Task<IReadOnlyList<SignInEvent>> ListImportantAsync(int count, CancellationToken cancellationToken) =>
        await context.SignInEvents.AsNoTracking()
            .Where(SignInEventImportance.Matters)
            .OrderByDescending(entry => entry.OccurredUtc)
            .ThenByDescending(entry => entry.Id)
            .Take(count)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<SignInEvent>> ListAlertsSinceAsync(DateTime sinceUtc, CancellationToken cancellationToken)
    {
        var whenSucceeded = SecurityAlertTriggers.AlertWhenSucceeded.ToList();
        var always = SecurityAlertTriggers.AlertAlways.ToList();
        var whenAnnounced = SecurityAlertTriggers.AlertWhenAnnounced.ToList();
        var waiting = SecurityAlertTriggers.Waiting.ToList();
        return await context.SignInEvents.AsNoTracking()
            .Where(entry => entry.OccurredUtc >= sinceUtc
                && (always.Contains(entry.Kind)
                    || (entry.Outcome == SignInEventOutcome.Succeeded && whenSucceeded.Contains(entry.Kind))
                    || (entry.Outcome == SignInEventOutcome.Announced && whenAnnounced.Contains(entry.Kind))
                    || (entry.Outcome == SignInEventOutcome.Reminder && waiting.Contains(entry.Kind))))
            .OrderBy(entry => entry.OccurredUtc)
            .ThenBy(entry => entry.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<SignInEvent>> ListByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        var idList = ids.ToList();
        return await context.SignInEvents.AsNoTracking().Where(entry => idList.Contains(entry.Id)).ToListAsync(cancellationToken);
    }

    public Task<int> DeleteOlderThanAsync(DateTime cutoffUtc, CancellationToken cancellationToken) =>
        context.SignInEvents.Where(entry => entry.OccurredUtc < cutoffUtc).ExecuteDeleteAsync(cancellationToken);
}
