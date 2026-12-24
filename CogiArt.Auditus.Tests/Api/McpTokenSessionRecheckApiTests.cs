// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Auditus.Api.Infrastructure.Repositories;
using CogiArt.Auditus.Tests.Integration;
using CogiArt.Common.Api.Mcp.Tokens;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// An access token next to a reset or a sign-out: it commits after the request passed its sign-in check and before the token is
/// stored. The token store, which the library asks in between, runs it.
/// </summary>
[TestFixture]
public class McpTokenSessionRecheckApiTests
{
    private const string TokensPath = "/api/mcp/tokens";
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(20);

    private AuditusApiFactory _factory = null!;
    private HttpClient _owner = null!;
    private Func<Task>? _inBetween;
    private AuditusDbContext? _holding;
    private Task? _background;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _inBetween = null;
        _holding = null;
        _background = null;
        var store = Substitute.For<IMcpTokenRepository>();
        store.AddWithinLimitAsync(default!, default, default, default).ReturnsForAnyArgs(async call =>
        {
            if (_inBetween is not null)
            {
                await _inBetween();
            }

            await using var context = TestDatabase.CreateContext();
            return await new McpTokenRepository<AuditusDbContext>(context).AddWithinLimitAsync(
                call.ArgAt<McpAccessToken>(0), call.ArgAt<int>(1), call.ArgAt<DateTime>(2), CancellationToken.None);
        });
        _factory = new AuditusApiFactory(services => services.AddSingleton(store));
        _owner = await _factory.CreateSignedInClientAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        if (_holding is not null)
        {
            await _holding.DisposeAsync();
        }

        if (_background is not null)
        {
            await _background.WaitAsync(Patience);
        }

        _owner.Dispose();
        _factory.Dispose();
        await TestDatabase.RemoveOwnerAsync();
        await TestDatabase.ResetAsync();
    }

    [Test]
    public async Task A_token_stored_after_a_reset_that_kept_the_owner_is_deleted_and_never_answered()
    {
        _inBetween = async () =>
        {
            await using var context = TestDatabase.CreateContext();
            await context.Database.ExecuteSqlAsync($"UPDATE owner_account SET own_door_mark = {OwnDoorMarks.AtHouse}");
            await new OwnerReset(context).ResetAsync(DateTime.UtcNow, false, CancellationToken.None);
        };

        await ShouldBeRefusedAsync(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_token_stored_after_a_reset_that_removed_the_owner_is_never_answered()
    {
        _inBetween = async () =>
        {
            await using var context = TestDatabase.CreateContext();
            await new OwnerReset(context).ResetAsync(DateTime.UtcNow, false, CancellationToken.None);
        };

        await ShouldBeRefusedAsync(HttpStatusCode.Unauthorized);
    }

    [TestCase(null)]
    [TestCase(OwnDoorMarks.AtHouse)]
    public async Task A_token_stored_while_a_reset_is_not_yet_committed_is_never_answered_and_none_remains(string? mark)
    {
        Task? reset = null;
        _inBetween = async () =>
        {
            await using (var context = TestDatabase.CreateContext())
            {
                await context.Database.ExecuteSqlAsync($"UPDATE owner_account SET own_door_mark = {mark}");
            }

            _holding = TestDatabase.CreateContext();
            await _holding.Database.BeginTransactionAsync();
            await _holding.Database.ExecuteSqlRawAsync("SELECT id FROM owner_session FOR UPDATE");
            reset = _background = Task.Run(async () =>
            {
                await using var context = TestDatabase.CreateContext();
                await new OwnerReset(context).ResetAsync(DateTime.UtcNow, false, CancellationToken.None);
            });
            await WaitUntilBlockedOrDoneAsync(reset, 1);
        };

        var request = _owner.PostAsJsonAsync(TokensPath, new { label = "laptop" });
        await WaitUntilBlockedOrDoneAsync(request, 2);
        _holding.ShouldNotBeNull();
        await _holding.Database.CommitTransactionAsync();
        reset.ShouldNotBeNull();
        await reset.WaitAsync(Patience);
        var response = await request;

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await response.Content.ReadAsStringAsync()).ShouldNotContain("\"token\":");
        (await CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_token_stored_after_signing_out_is_deleted_and_never_answered()
    {
        _inBetween = async () =>
        {
            await using var context = TestDatabase.CreateContext();
            await new OwnerSessionRepository(context).RevokeAllAsync(DateTime.UtcNow, CancellationToken.None);
        };

        await ShouldBeRefusedAsync(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_token_stored_while_signing_out_everywhere_is_not_yet_committed_is_deleted_and_never_answered()
    {
        _inBetween = async () =>
        {
            _holding = TestDatabase.CreateContext();
            await _holding.Database.BeginTransactionAsync();
            await _holding.Database.ExecuteSqlRawAsync("SELECT id FROM owner_session FOR UPDATE");
            _background = Task.Run(async () =>
            {
                await using var context = TestDatabase.CreateContext();
                await new OwnerSessionRepository(context).RevokeAllAsync(DateTime.UtcNow, CancellationToken.None);
            });
            await WaitUntilBlockedOrDoneAsync(_background, 1);
        };

        var request = _owner.PostAsJsonAsync(TokensPath, new { label = "laptop" });
        await WaitUntilBlockedOrDoneAsync(request, 2);
        _holding.ShouldNotBeNull();
        await _holding.Database.CommitTransactionAsync();
        _background.ShouldNotBeNull();
        await _background.WaitAsync(Patience);
        var response = await request;

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await response.Content.ReadAsStringAsync()).ShouldNotContain("\"token\":");
        (await CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_token_stored_after_only_the_version_moved_is_deleted_and_answered_as_a_conflict()
    {
        _inBetween = async () =>
        {
            await using var context = TestDatabase.CreateContext();
            await context.OwnerAccounts.ExecuteUpdateAsync(
                setters => setters.SetProperty(owner => owner.CredentialVersion, owner => owner.CredentialVersion + 1));
        };

        var response = await ShouldBeRefusedAsync(HttpStatusCode.Conflict);

        var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        problem.GetProperty(ProblemCodes.Member).GetString().ShouldBe(ProblemCodes.AccessDataMoved);
    }

    [Test]
    public async Task A_token_of_a_session_that_still_counts_is_answered_and_stored()
    {
        var response = await _owner.PostAsJsonAsync(TokensPath, new { label = "laptop" });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await CountAsync()).ShouldBe(1);
    }

    private async Task<HttpResponseMessage> ShouldBeRefusedAsync(HttpStatusCode status)
    {
        var response = await _owner.PostAsJsonAsync(TokensPath, new { label = "laptop" });

        response.StatusCode.ShouldBe(status);
        (await response.Content.ReadAsStringAsync()).ShouldNotContain("\"token\":");
        (await CountAsync()).ShouldBe(0);
        return response;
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

    private static async Task<int> CountAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.Set<McpAccessToken>().CountAsync();
    }
}
