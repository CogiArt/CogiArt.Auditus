// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Common.Api.Core;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Auditus.Api.Infrastructure.Repositories;

/// <summary>
/// Stores the assistant history. A message is expired when it is at or before "now minus the retention days" of
/// <see cref="IConversationRetention"/>; a read returns only the others by the value held, the sweep deletes exactly the expired ones
/// by a value asked fresh. While the value is not known nothing is hidden and nothing deleted.
/// </summary>
/// <param name="context">Database context of the current scope</param>
/// <param name="timeProvider">Names now, from which the retention boundary is counted</param>
/// <param name="retention">How long a message is kept</param>
public sealed class AssistantHistoryRepository(
    AuditusDbContext context, TimeProvider timeProvider, IConversationRetention retention) : IAssistantHistoryRepository
{
    public async Task AddAsync(IReadOnlyList<AssistantMessage> messages, CancellationToken cancellationToken)
    {
        context.AssistantMessages.AddRange(messages);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AssistantMessage>> ListAsync(int take, CancellationToken cancellationToken)
    {
        var messages = context.AssistantMessages.AsNoTracking();
        if (retention.ExpiredAtOrBefore(Now()) is { } boundary)
        {
            messages = messages.Where(message => message.CreatedUtc > boundary);
        }

        var newest = await messages
            .OrderByDescending(message => message.CreatedUtc).ThenByDescending(message => message.Id)
            .Take(Math.Max(take, 0))
            .ToListAsync(cancellationToken);
        newest.Reverse();
        return newest;
    }

    public async Task<int?> DeleteExpiredAsync(CancellationToken cancellationToken)
    {
        if (await retention.ExpiredAtOrBeforeFreshAsync(Now(), cancellationToken) is not { } boundary)
        {
            return null;
        }

        return await context.AssistantMessages.Where(message => message.CreatedUtc <= boundary).ExecuteDeleteAsync(cancellationToken);
    }

    public Task<int> DeleteAllAsync(CancellationToken cancellationToken) =>
        context.AssistantMessages.ExecuteDeleteAsync(cancellationToken);

    private DateTime Now() => timeProvider.GetUtcNow().UtcDateTime;
}
