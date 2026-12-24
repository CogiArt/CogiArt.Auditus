// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using CogiArt.Auditus.Api.Domain.Constants;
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
/// check and before the code is stored. The reader of the shared providers, which the library asks in between, runs it.
/// </summary>
[TestFixture]
public class LinkCodeSessionRecheckApiTests
{
    private const string CodesPath = "/api/app-link/codes";

    private AuditusApiFactory _factory = null!;
    private HttpClient _owner = null!;
    private bool _signOutInBetween;
    private bool _moveVersionInBetween;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _signOutInBetween = false;
        _moveVersionInBetween = false;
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

            return false;
        });
        _factory = new AuditusApiFactory(services => services.AddSingleton(reader));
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
    public async Task A_code_of_a_session_that_still_counts_is_answered_and_waits()
    {
        var response = await _owner.PostAsync(CodesPath, null);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        await using var context = TestDatabase.CreateContext();
        (await context.Set<AppLinkClient>().CountAsync(link => link.State == AppLinkClientState.Waiting)).ShouldBe(1);
    }
}
