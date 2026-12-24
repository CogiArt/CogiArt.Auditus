// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Auditus.Api.Infrastructure.Repositories;
using CogiArt.Auditus.Tests.Integration;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Source;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// A link code next to "sign out everywhere" or another change of the access data: it commits after the request passed its sign-in
/// check and before the code is stored, or while a reset of the sign-in, signing out everywhere or a password change is written and not yet committed. The reader of the shared
/// providers, which the library asks in between, runs it.
/// </summary>
[TestFixture]
public class LinkCodeSessionRecheckApiTests
{
    private const string CodesPath = "/api/app-link/codes";
    private const string VoidWaiting = "DELETE FROM app_link_client WHERE state = 'Waiting'";
    private const string RaiseVersion = "UPDATE owner_account SET credential_version = credential_version + 1";
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(20);

    private AuditusApiFactory _factory = null!;
    private HttpClient _owner = null!;
    private bool _signOutInBetween;
    private bool _moveVersionInBetween;
    private string[]? _openInBetween;
    private AuditusDbContext? _writing;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _signOutInBetween = false;
        _moveVersionInBetween = false;
        _openInBetween = null;
        var reader = Substitute.For<ISharedAiProviderReader>();
        reader.IsLockedAsync(Arg.Any<CancellationToken>()).Returns(async _ =>
        {
            if (_signOutInBetween)
            {
                await using var context = TestDatabase.CreateContext();
                await new OwnerSessionRepository(context).RevokeAllAsync(DateTime.UtcNow, CancellationToken.None);
            }

            if (_moveVersionInBetween)
            {
                await using var context = TestDatabase.CreateContext();
                await context.OwnerAccounts.ExecuteUpdateAsync(
                    setters => setters.SetProperty(owner => owner.CredentialVersion, owner => owner.CredentialVersion + 1));
            }

            if (_openInBetween is { } statements)
            {
                _openInBetween = null;
                _writing = TestDatabase.CreateContext();
                await _writing.Database.BeginTransactionAsync();
                foreach (var statement in statements)
                {
                    await _writing.Database.ExecuteSqlRawAsync(statement);
                }
            }

            return false;
        });
        _factory = new AuditusApiFactory(services => services.AddSingleton(reader));
        _owner = await _factory.CreateSignedInClientAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        if (_writing is not null)
        {
            await _writing.DisposeAsync();
            _writing = null;
        }

        _owner.Dispose();
        _factory.Dispose();
        await TestDatabase.RemoveOwnerAsync();
        await TestDatabase.ResetAsync();
    }

    [Test]
    public async Task A_code_stored_after_signing_out_everywhere_is_voided_and_never_answered()
    {
        _signOutInBetween = true;

        var response = await _owner.PostAsync(CodesPath, null);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await response.Content.ReadAsStringAsync()).ShouldNotContain("\"code\":");
        await using var context = TestDatabase.CreateContext();
        (await context.Set<AppLinkClient>().CountAsync(link => link.State == AppLinkClientState.Waiting)).ShouldBe(0);
    }

    [Test]
    public async Task A_code_stored_after_only_the_version_moved_is_voided_and_answered_as_a_conflict()
    {
        _moveVersionInBetween = true;

        var response = await _owner.PostAsync(CodesPath, null);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        problem.GetProperty(ProblemCodes.Member).GetString().ShouldBe(ProblemCodes.AccessDataMoved);
        await using var context = TestDatabase.CreateContext();
        (await context.Set<AppLinkClient>().CountAsync(link => link.State == AppLinkClientState.Waiting)).ShouldBe(0);
    }

    [Test]
    public async Task A_code_stored_while_a_reset_is_not_yet_committed_is_voided_and_never_answered()
    {
        var response = await PostBesideAsync(VoidWaiting, "DELETE FROM owner_account");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        await ShouldHaveNoCodeAsync(response);
    }

    [Test]
    public async Task A_code_stored_while_signing_out_everywhere_is_not_yet_committed_is_voided_and_never_answered()
    {
        var response = await PostBesideAsync(
            RaiseVersion, VoidWaiting, "UPDATE owner_session SET revoked_utc = now() WHERE revoked_utc IS NULL");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        await ShouldHaveNoCodeAsync(response);
    }

    [Test]
    public async Task A_code_stored_while_a_password_change_is_not_yet_committed_is_voided_and_answered_as_a_conflict()
    {
        var response = await PostBesideAsync(
            "UPDATE owner_account SET password_hash = 'changed', credential_version = credential_version + 1", VoidWaiting);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        await ShouldHaveNoCodeAsync(response);
    }

    [Test]
    public async Task A_code_of_a_session_that_still_counts_is_answered_and_waits()
    {
        var response = await _owner.PostAsync(CodesPath, null);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        await using var context = TestDatabase.CreateContext();
        (await context.Set<AppLinkClient>().CountAsync(link => link.State == AppLinkClientState.Waiting)).ShouldBe(1);
    }

    private async Task<HttpResponseMessage> PostBesideAsync(params string[] statements)
    {
        _openInBetween = statements;
        var request = _owner.PostAsync(CodesPath, null);
        await WaitUntilBlockedOrDoneAsync(request);
        _writing.ShouldNotBeNull();
        await _writing.Database.CommitTransactionAsync();
        return await request;
    }

    private static async Task ShouldHaveNoCodeAsync(HttpResponseMessage response)
    {
        (await response.Content.ReadAsStringAsync()).ShouldNotContain("\"code\":");
        await using var context = TestDatabase.CreateContext();
        (await context.Set<AppLinkClient>().CountAsync(link => link.State == AppLinkClientState.Waiting)).ShouldBe(0);
    }

    private async Task WaitUntilBlockedOrDoneAsync(Task request)
    {
        await using var observer = TestDatabase.CreateContext();
        using var timeout = new CancellationTokenSource(Patience);
        while (!request.IsCompleted
               && (_writing is null || await observer.Database.SqlQueryRaw<int>(
                   "SELECT count(*)::int AS \"Value\" FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'")
                   .SingleAsync(timeout.Token) == 0))
        {
            await Task.Delay(PollInterval, timeout.Token);
        }
    }
}
