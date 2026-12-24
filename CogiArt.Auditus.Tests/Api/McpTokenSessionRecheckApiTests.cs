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

    private AuditusApiFactory _factory = null!;
    private HttpClient _owner = null!;
    private Func<Task>? _inBetween;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _inBetween = null;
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

    private static async Task<int> CountAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.Set<McpAccessToken>().CountAsync();
    }
}
