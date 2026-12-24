// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Auditus.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// A pairing code asked for while a reset is written and not yet committed: the reset is held in the middle, after it has read what it
/// ends, by a lock on the session rows.
/// </summary>
[TestFixture]
public class VaultPairingCodeResetApiTests
{
    private const string PairingCodePath = "/api/vault/pairing-code";
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(20);

    private AuditusApiFactory _factory = null!;
    private HttpClient _owner = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _factory = new AuditusApiFactory();
        _owner = await _factory.CreateSignedInClientAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        _owner.Dispose();
        _factory.Dispose();
        await TestDatabase.RemoveOwnerAsync();
        await TestDatabase.ResetAsync();
    }

    [TestCase(null)]
    [TestCase(OwnDoorMarks.AtHouse)]
    public async Task A_code_asked_for_while_a_reset_runs_is_neither_stored_nor_answered(string? mark)
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await context.Database.ExecuteSqlAsync($"UPDATE owner_account SET own_door_mark = {mark}");
        }

        await using var holding = TestDatabase.CreateContext();
        await using var hold = await holding.Database.BeginTransactionAsync();
        await holding.Database.ExecuteSqlRawAsync("SELECT id FROM owner_session FOR UPDATE");
        var reset = Task.Run(async () =>
        {
            await using var context = TestDatabase.CreateContext();
            await new OwnerReset(context).ResetAsync(DateTime.UtcNow, false, CancellationToken.None);
        });
        await WaitUntilBlockedOrDoneAsync(reset, 1);

        var request = _owner.PostAsync(PairingCodePath, content: null);
        await WaitUntilBlockedOrDoneAsync(request, 2);
        await hold.CommitAsync();
        await reset.WaitAsync(Patience);
        var response = await request;

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await response.Content.ReadAsStringAsync()).ShouldNotContain("\"code\":");
        await using var check = TestDatabase.CreateContext();
        (await check.ChannelVaults.CountAsync(vault => vault.PairingCodeHash != null)).ShouldBe(0);
    }

    private static async Task WaitUntilBlockedOrDoneAsync(Task task, int blockedSessions)
    {
        await using var observer = TestDatabase.CreateContext();
        using var timeout = new CancellationTokenSource(Patience);
        while (!task.IsCompleted
               && await observer.Database.SqlQueryRaw<int>(
                   "SELECT count(*)::int AS \"Value\" FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'")
                   .SingleAsync(timeout.Token) < blockedSessions)
        {
            await Task.Delay(PollInterval, timeout.Token);
        }
    }
}
