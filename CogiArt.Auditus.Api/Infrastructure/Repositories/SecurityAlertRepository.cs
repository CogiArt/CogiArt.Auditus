// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CogiArt.Auditus.Api.Infrastructure.Repositories;

/// <summary>
/// Reads and claims the security alerts of the event ledger. The claim is one conditional update (only open, unreported rows), so a row
/// is never claimed twice; the release touches only rows that are claimed (the dispatcher passes <see cref="CancellationToken.None"/>
/// to it after a delivery, so a release is never cut off). The rows of one message share one claim time and two messages never do (the
/// dispatcher sees to it), so the count of distinct claim times is the count of messages.
/// The primary key of a notice is the library's id, so also two hand-overs at the same moment store it once. A notice, its alert and its
/// row of the sign-in log are written in one save: all or nothing.
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class SecurityAlertRepository(AuditusDbContext context) : ISecurityAlertRepository
{
    public async Task<IReadOnlySet<string>> ListKeysSinceAsync(DateTime sinceUtc, CancellationToken cancellationToken) =>
        (await context.OwnerNotificationEvents.AsNoTracking()
            .Where(row => row.Kind == OwnerNotificationKind.Security && row.ConditionSinceUtc >= sinceUtc)
            .Select(row => row.SubjectKey)
            .ToListAsync(cancellationToken))
        .ToHashSet(StringComparer.Ordinal);

    public Task<int> CountReportedSinceAsync(string keyPrefix, DateTime sinceUtc, CancellationToken cancellationToken) =>
        context.OwnerNotificationEvents
            .Where(row => row.Kind == OwnerNotificationKind.Security
                && row.ReportedUtc != null
                && row.ReportedUtc >= sinceUtc
                && row.SubjectKey.StartsWith(keyPrefix))
            .Select(row => row.ReportedUtc)
            .Distinct()
            .CountAsync(cancellationToken);

    public Task<int> ClaimAsync(IReadOnlyList<Guid> ids, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var idList = ids.ToList();
        return context.OwnerNotificationEvents
            .Where(row => idList.Contains(row.Id)
                && row.Kind == OwnerNotificationKind.Security
                && row.ReportedUtc == null
                && row.ResolvedUtc == null)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(row => row.ReportedUtc, (DateTime?)nowUtc)
                    .SetProperty(row => row.ResolvedUtc, (DateTime?)nowUtc),
                cancellationToken);
    }

    public async Task ReleaseAsync(IReadOnlyList<Guid> ids, DateTime dueUtc, CancellationToken cancellationToken)
    {
        var idList = ids.ToList();
        await context.OwnerNotificationEvents
            .Where(row => idList.Contains(row.Id) && row.Kind == OwnerNotificationKind.Security && row.ReportedUtc != null)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(row => row.ReportedUtc, (DateTime?)null)
                    .SetProperty(row => row.ResolvedUtc, (DateTime?)null)
                    .SetProperty(row => row.DueUtc, dueUtc),
                cancellationToken);
    }

    public async Task AddNoticeAsync(
        OwnerSecurityNotice notice, OwnerNotificationEvent alert, SignInEvent? logRow, CancellationToken cancellationToken)
    {
        if (await context.OwnerSecurityNotices.AnyAsync(row => row.Id == notice.Id, cancellationToken))
        {
            return;
        }

        context.OwnerSecurityNotices.Add(notice);
        context.OwnerNotificationEvents.Add(alert);
        if (logRow is not null)
        {
            context.SignInEvents.Add(logRow);
        }

        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
        }
        finally
        {
            context.Entry(notice).State = EntityState.Detached;
            context.Entry(alert).State = EntityState.Detached;
            if (logRow is not null)
            {
                context.Entry(logRow).State = EntityState.Detached;
            }
        }
    }

    public async Task<IReadOnlyList<OwnerSecurityNotice>> ListNoticesAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        var idList = ids.ToList();
        return await context.OwnerSecurityNotices.AsNoTracking().Where(row => idList.Contains(row.Id)).ToListAsync(cancellationToken);
    }

    public Task<int> DeleteNoticesBeforeAsync(DateTime cutoffUtc, CancellationToken cancellationToken) =>
        context.OwnerSecurityNotices.Where(row => row.OccurredUtc < cutoffUtc).ExecuteDeleteAsync(cancellationToken);
}
