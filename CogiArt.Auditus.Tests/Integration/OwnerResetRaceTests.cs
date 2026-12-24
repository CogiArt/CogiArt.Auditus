// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Auditus.Tests.Architecture;
using CogiArt.Common.Api.AppLink.Source;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// The reset of the server against a link code that is exchanged at the same moment on a second connection: the exchange holds the lock
/// of the waiting row, the reset has to wait for it, and after both committed no app is connected. Runs for the command line reset and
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
        AssertNoAppSurvivesAsync(context => context.Database.ExecuteSqlRawAsync(ScriptResetSql()));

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
        await WaitUntilBlockedAsync(running);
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

    private static async Task WaitUntilBlockedAsync(Task reset)
    {
        await using var observer = TestDatabase.CreateContext();
        using var timeout = new CancellationTokenSource(Patience);
        while (await observer.Database.SqlQueryRaw<int>(
                   "SELECT count(*)::int AS \"Value\" FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'")
                   .SingleAsync(timeout.Token) == 0)
        {
            reset.IsCompleted.ShouldBeFalse("the reset ended without waiting for the exchange");
            await Task.Delay(PollInterval, timeout.Token);
        }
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
