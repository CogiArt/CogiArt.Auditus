// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Common.Api.Mcp;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// The restore cleanup takes its locks in the order of a new access token: the token table first, then the owner row.
/// </summary>
[TestFixture]
public class AfterRestoreLockOrderTests
{
    private static readonly DateTime Now = new(2026, 12, 25, 8, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        await using var context = TestDatabase.CreateContext();
        context.OwnerAccounts.Add(new OwnerAccount
        {
            Id = SingleRowIds.OwnerAccount, PasswordHash = "stored-hash", CreatedUtc = Now, PasswordChangedUtc = Now,
        });
        await context.SaveChangesAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
    }

    [Test]
    public async Task While_the_token_table_is_held_the_cleanup_waits_without_holding_the_owner_row()
    {
        await using var holding = TestDatabase.CreateContext();
        await using var hold = await holding.Database.BeginTransactionAsync();
        await holding.Database.ExecuteSqlRawAsync(McpTables.LockSql);
        var cleanup = Task.Run(async () =>
        {
            await using var context = TestDatabase.CreateContext();
            await new AfterRestoreCleanup(context).EndAsync(Now, CancellationToken.None);
        });
        await WaitForALockWaitAsync(cleanup);

        await using (var probe = TestDatabase.CreateContext())
        {
            await Should.NotThrowAsync(() => probe.Database.ExecuteSqlRawAsync("SELECT id FROM owner_account FOR UPDATE NOWAIT"));
        }

        await hold.CommitAsync();
        await cleanup.WaitAsync(Patience);
    }

    internal static async Task WaitForALockWaitAsync(Task task)
    {
        await using var observer = TestDatabase.CreateContext();
        using var timeout = new CancellationTokenSource(Patience);
        while (!task.IsCompleted
               && await observer.Database.SqlQueryRaw<int>(
                   "SELECT count(*)::int AS \"Value\" FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'")
                   .SingleAsync(timeout.Token) == 0)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(20), timeout.Token);
        }
    }
}
