// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Common.Api.Core;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Auditus.Api.Infrastructure.Repositories;

/// <summary>
/// Stores the assistant history. The thread expires as a whole, <see cref="KcConversationRetention.Days"/> days after its newest
/// message: a read returns nothing of an expired thread, the sweep deletes exactly such a thread (the check is part of the delete),
/// and a new message first deletes it, so it never comes back.
/// </summary>
/// <param name="context">Database context of the current scope</param>
/// <param name="timeProvider">Names now, from which the retention boundary is counted</param>
public sealed class AssistantHistoryRepository(AuditusDbContext context, TimeProvider timeProvider) : IAssistantHistoryRepository
{
    public async Task AddAsync(IReadOnlyList<AssistantMessage> messages, CancellationToken cancellationToken)
    {
        await DeleteExpiredAsync(cancellationToken);
        context.AssistantMessages.AddRange(messages);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AssistantMessage>> ListAsync(int take, CancellationToken cancellationToken)
    {
        var boundary = Boundary();
        var newest = await context.AssistantMessages.AsNoTracking()
            .Where(message => context.AssistantMessages.Any(newer => newer.CreatedUtc > boundary))
            .OrderByDescending(message => message.CreatedUtc).ThenByDescending(message => message.Id)
            .Take(Math.Max(take, 0))
            .ToListAsync(cancellationToken);
        newest.Reverse();
        return newest;
    }

    public Task<int> DeleteExpiredAsync(CancellationToken cancellationToken)
    {
        var boundary = Boundary();
        return context.AssistantMessages
            .Where(message => !context.AssistantMessages.Any(newer => newer.CreatedUtc > boundary))
            .ExecuteDeleteAsync(cancellationToken);
    }

    public Task<int> DeleteAllAsync(CancellationToken cancellationToken) =>
        context.AssistantMessages.ExecuteDeleteAsync(cancellationToken);

    private DateTime Boundary() =>
        KcConversationRetention.ExpiredAtOrBefore(timeProvider.GetUtcNow().UtcDateTime);
}
