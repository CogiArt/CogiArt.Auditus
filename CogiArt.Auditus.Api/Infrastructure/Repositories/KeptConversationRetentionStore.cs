// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Common.Api.Retention;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Auditus.Api.Infrastructure.Repositories;

/// <summary>
/// Keeps the house's conversation retention in the one row of <c>kept_conversation_retention</c>. A change reads and writes under an
/// advisory lock of its transaction; a failing read or write throws, because an empty answer would read as the default.
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class KeptConversationRetentionStore(AuditusDbContext context) : IKeptConversationRetention
{
    public Task<byte[]?> ReadAsync(CancellationToken cancellationToken) =>
        context.Set<KeptConversationRetention>().AsNoTracking()
            .Where(row => row.Id == SingleRowIds.KeptConversationRetention)
            .Select(row => row.Content)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task ChangeAsync(Func<byte[]?, byte[]?> change, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.Database.ExecuteSqlRawAsync(
            "SELECT pg_advisory_xact_lock(hashtextextended('kept_conversation_retention', 0))", cancellationToken);
        if (change(await ReadAsync(cancellationToken)) is { } content)
        {
            await context.Database.ExecuteSqlAsync(
                $"INSERT INTO kept_conversation_retention (id, content) VALUES ({SingleRowIds.KeptConversationRetention}, {content}) ON CONFLICT (id) DO UPDATE SET content = EXCLUDED.content",
                cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }
}
