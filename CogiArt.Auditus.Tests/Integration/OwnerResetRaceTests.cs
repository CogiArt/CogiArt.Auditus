// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Auditus.Api.Infrastructure.Repositories;
using CogiArt.Auditus.Tests.Architecture;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Auditus.Api.Domain.Services;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// The reset of the server against a link code that is exchanged at the same moment on a second connection: the exchange holds the lock
/// of the waiting row, the reset has to wait for it, and after both committed no app is connected. And the reset against "sign out
/// everywhere" while a code waits: both take the owner row first, so both finish. Runs for the command line reset and
/// for the statements of <c>reset-password.ps1</c>.
/// </summary>
[TestFixture]
public class OwnerResetRaceTests
{
    private static readonly DateTime Now = new(2026, 12, 5, 9, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(20);

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
    }

    [TearDown]
    public Task TearDown() => TestDatabase.RemoveOwnerAsync();

    [Test]
    public Task A_code_exchanged_during_the_command_line_reset_leaves_no_connected_app() =>
        AssertNoAppSurvivesAsync(context => new OwnerReset(context).ResetAsync(Now, false, CancellationToken.None));

    [Test]
    public Task A_code_exchanged_during_the_script_reset_leaves_no_connected_app() =>
        AssertNoAppSurvivesAsync(context => RunScriptResetAsync(context));

    [Test]
    public Task The_command_line_reset_and_signing_out_everywhere_both_finish_with_a_waiting_code() =>
        AssertBothFinishAsync(context => new OwnerReset(context).ResetAsync(Now, false, CancellationToken.None));

    [Test]
    public Task The_script_reset_and_signing_out_everywhere_both_finish_with_a_waiting_code() =>
        AssertBothFinishAsync(context => RunScriptResetAsync(context));

    [TestCase("move-running")]
    [TestCase("a value of a later version")]
    public async Task The_script_reset_refuses_a_marked_owner_and_changes_nothing(string mark)
    {
        await SeedOwnerAsync();
        await SeedWaitingCodeAsync();
        await using (var context = TestDatabase.CreateContext())
        {
            await context.Database.ExecuteSqlAsync($"UPDATE owner_account SET own_door_mark = {mark}");
        }

        await using var resetting = TestDatabase.CreateContext();
        await Should.ThrowAsync<PostgresException>(() => RunScriptResetAsync(resetting));

        await using var check = TestDatabase.CreateContext();
        (await check.OwnerAccounts.CountAsync()).ShouldBe(1);
        (await check.Set<AppLinkClient>().CountAsync()).ShouldBe(1);
        (await check.SignInEvents.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task The_script_reset_keeps_the_owner_row_when_the_sign_in_is_at_the_house()
    {
        await SeedOwnerAsync();
        await SeedWaitingCodeAsync();
        await ActingSession.SeedAsync(Now);
        await using (var context = TestDatabase.CreateContext())
        {
            await context.Database.ExecuteSqlAsync($"UPDATE owner_account SET own_door_mark = {OwnDoorMarks.AtHouse}");
        }

        await using var resetting = TestDatabase.CreateContext();
        await RunScriptResetAsync(resetting);

        await using var check = TestDatabase.CreateContext();
        OwnDoor.IsOpen(await check.OwnerAccounts.SingleAsync()).ShouldBeFalse();
        (await check.OwnerSessions.CountAsync()).ShouldBe(0);
        (await check.Set<AppLinkClient>().CountAsync()).ShouldBe(0);
        (await check.SignInEvents.CountAsync()).ShouldBe(1);
    }

    private static async Task AssertBothFinishAsync(Func<AuditusDbContext, Task> reset)
    {
        await SeedOwnerAsync();
        await SeedWaitingCodeAsync();
        await using var holding = TestDatabase.CreateContext();
        await using var hold = await holding.Database.BeginTransactionAsync();
        await holding.Database.ExecuteSqlRawAsync("SELECT id FROM app_link_client FOR UPDATE");

        await using var resetting = TestDatabase.CreateContext();
        var resetRunning = Task.Run(() => reset(resetting));
        await WaitUntilBlockedAsync(resetRunning, 1);
        await using var signingOut = TestDatabase.CreateContext();
        var signOutRunning = Task.Run(() => new OwnerSessionRepository(signingOut).RevokeAllAsync(Now, CancellationToken.None));
        await WaitUntilBlockedAsync(signOutRunning, 2);
        await hold.CommitAsync();

        await Task.WhenAll(resetRunning, signOutRunning).WaitAsync(Patience);
        await using var check = TestDatabase.CreateContext();
        (await check.OwnerAccounts.CountAsync()).ShouldBe(0);
        (await check.Set<AppLinkClient>().CountAsync()).ShouldBe(0);
    }

    private static async Task SeedOwnerAsync()
    {
        await using var context = TestDatabase.CreateContext();
        context.OwnerAccounts.Add(new OwnerAccount
        {
            Id = SingleRowIds.OwnerAccount, PasswordHash = "reset-race-hash", CreatedUtc = Now, PasswordChangedUtc = Now,
        });
        await context.SaveChangesAsync();
    }

    private static async Task AssertNoAppSurvivesAsync(Func<AuditusDbContext, Task> reset)
    {
        var id = await SeedWaitingCodeAsync();
        await using var exchanging = TestDatabase.CreateContext();
        await using var exchange = await exchanging.Database.BeginTransactionAsync();
        var repository = new AppLinkClientRepository<AuditusDbContext>(exchanging);
        (await repository.ActivateAsync(id, "app", new string('a', 64), "protected-link-key", Now, CancellationToken.None))
            .ShouldBeTrue();

        await using var resetting = TestDatabase.CreateContext();
        var running = Task.Run(() => reset(resetting));
        await WaitUntilBlockedAsync(running, 1);
        await exchange.CommitAsync();
        await running.WaitAsync(Patience);

        await using var check = TestDatabase.CreateContext();
        var link = await check.Set<AppLinkClient>().AsNoTracking().SingleAsync();
        link.State.ShouldBe(AppLinkClientState.Revoked);
        link.RevokedUtc.ShouldNotBeNull();
        (await check.SignInEvents.SingleAsync()).Kind.ShouldBe(SignInEventKind.SignInReset);
    }

    private static async Task<Guid> SeedWaitingCodeAsync()
    {
        await using var context = TestDatabase.CreateContext();
        var client = new AppLinkClient
        {
            Id = Guid.NewGuid(),
            State = AppLinkClientState.Waiting,
            CodeHash = new string('b', 64),
            ProtectedCodeSecret = "protected-code-secret",
            CodeExpiresUtc = Now.AddMinutes(10),
            AllowedSections = "ai-providers",
            CreatedUtc = Now,
        };
        context.Add(client);
        await context.SaveChangesAsync();
        return client.Id;
    }

    private static async Task WaitUntilBlockedAsync(Task waiting, int blockedSessions)
    {
        await using var observer = TestDatabase.CreateContext();
        using var timeout = new CancellationTokenSource(Patience);
        while (await observer.Database.SqlQueryRaw<int>(
                   "SELECT count(*)::int AS \"Value\" FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'")
                   .SingleAsync(timeout.Token) < blockedSessions)
        {
            waiting.IsCompleted.ShouldBeFalse("the statement ended without waiting for the lock");
            await Task.Delay(PollInterval, timeout.Token);
        }
    }

    /// <summary>Runs the statements in one transaction, as psql does with its one <c>-c</c> call.</summary>
    private static async Task RunScriptResetAsync(AuditusDbContext context)
    {
        await using var transaction = await context.Database.BeginTransactionAsync();
        await context.Database.ExecuteSqlRawAsync(ScriptResetSql());
        await transaction.CommitAsync();
    }

    private static string ScriptResetSql()
    {
        var script = File.ReadAllText(
            Path.Combine(Path.GetDirectoryName(RepositoryPaths.ApiRoot())!, "scripts", "reset-password.ps1"));
        var assignment = Regex.Match(script, """^\$deleteSql = (?:"[^"]*"\s*\+\s*)*"[^"]*" *\r?$""", RegexOptions.Multiline);
        assignment.Success.ShouldBeTrue();
        var sql = string.Concat(Regex.Matches(assignment.Value, "\"([^\"]*)\"").Select(part => part.Groups[1].Value));
        return Regex.Replace(sql, @"\$(\w+)", variable =>
            Regex.Match(script, $@"^\${variable.Groups[1].Value} = (\d+)", RegexOptions.Multiline).Groups[1].Value);
    }
}
