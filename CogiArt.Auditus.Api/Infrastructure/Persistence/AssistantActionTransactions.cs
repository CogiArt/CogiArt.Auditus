// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Auditus.Api.Infrastructure.Persistence;

/// <summary>
/// Opens an action transaction on the database context of the scope, which the narrow commands and the audit repository share, so the
/// change of an action and its audit entry commit together. Disposing without a commit rolls back.
/// Each one holds a common database lock until it ends, so between writers that take this lock a value read inside it is still the value when its entry is written.
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class AssistantActionTransactions(AuditusDbContext context) : IAssistantActionTransactions
{
    public async Task<IAssistantActionTransaction> BeginAsync(CancellationToken cancellationToken)
    {
        var transaction = new AssistantActionTransaction(await context.Database.BeginTransactionAsync(cancellationToken));
        try
        {
            await context.Database.ExecuteSqlRawAsync(
                "SELECT pg_advisory_xact_lock(hashtextextended('assistant_action_log', 0))", cancellationToken);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }

        return transaction;
    }
}
