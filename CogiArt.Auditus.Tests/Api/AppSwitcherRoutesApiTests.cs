// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Tests.Integration;
using CogiArt.Common.Api.AppLink.SignIn;
using CogiArt.Common.Api.AppLink.SignIn.Emergency;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The routes behind the switcher between the apps of the shared sign-in, through the real pipeline: the one for this app's own pages
/// checks the session itself, and the list of the apps linked to Auditus is for an unrestricted owner session only. Auditus offers no
/// sign-in to other apps and is not linked in these tests, so both lists are empty.
/// </summary>
[TestFixture]
[NonParallelizable]
public class AppSwitcherRoutesApiTests
{
    private const string AppsPath = "/api/app-link/sign-in/apps";
    private const string SectionPath = "/api/app-link/sections/apps";
    private const string ClientAppsPath = "/api/app-link/clients/apps";
    private const string FixedListener = "http://127.0.0.1:5080";

    private AuditusApiFactory _factory = null!;
    private HttpClient _client = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.EndSessionsAsync();
        await TestDatabase.RemoveOwnerAsync();
        _factory = new AuditusApiFactory(settings: new Dictionary<string, string?> { [WebHostDefaults.ServerUrlsKey] = FixedListener });
        _client = await _factory.CreateSignedInClientAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        _client.Dispose();
        _factory.Dispose();
        await TestDatabase.RemoveOwnerAsync();
        await TestDatabase.ResetAsync();
    }

    [TestCase(AppsPath)]
    [TestCase(SectionPath)]
    [TestCase(ClientAppsPath)]
    public async Task Without_a_session_the_route_answers_401(string path)
    {
        using var client = _factory.CreateGuardedClient();

        (await client.GetAsync(path)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task An_owner_session_does_not_open_the_section_of_a_linked_app() =>
        (await _client.GetAsync(SectionPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

    [Test]
    public async Task An_own_session_reads_the_list() => await ShouldListNothingAsync(AppsPath);

    [Test]
    public async Task A_recovery_session_of_the_own_door_is_refused()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await context.OwnerSessions.ExecuteUpdateAsync(setters => setters.SetProperty(session => session.RecoveryRestricted, true));
        }

        (await _client.GetAsync(AppsPath)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task A_session_from_the_other_app_reads_the_list()
    {
        await MakeDerivedAsync(restricted: false);

        await ShouldListNothingAsync(AppsPath);
    }

    [Test]
    public async Task A_restricted_session_from_the_other_app_is_refused()
    {
        await MakeDerivedAsync(restricted: true);

        (await _client.GetAsync(AppsPath)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task The_session_of_an_emergency_link_is_refused_both_lists()
    {
        await OwnerMoveMark.SetAsync(OwnDoorMarks.AtHouse);
        var value = await CreateEmergencyLinkAsync();
        using var client = _factory.CreateGuardedClient();
        (await client.PostAsJsonAsync("/" + SignInRoutes.Once, new { value })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await client.GetAsync(AppsPath)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await client.GetAsync(ClientAppsPath)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    // What the library's --emergency-link does; the command itself writes to a terminal only, which a test run has not.
    private async Task<string> CreateEmergencyLinkAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var creation = scope.ServiceProvider.GetRequiredService<EmergencyLinkCreation>();
        (await creation.RefusalAsync()).ShouldBeNull();
        var address = string.Empty;
        await creation.CreateAsync(link =>
        {
            address = link;
            return Task.CompletedTask;
        });

        return address[(address.IndexOf(EmergencyLinkRules.Fragment, StringComparison.Ordinal) + EmergencyLinkRules.Fragment.Length)..];
    }

    [Test]
    public async Task The_owner_reads_the_list_of_linked_apps() => await ShouldListNothingAsync(ClientAppsPath);

    [Test]
    public async Task A_recovery_session_may_not_read_the_list_of_linked_apps()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await context.OwnerSessions.ExecuteUpdateAsync(setters => setters.SetProperty(session => session.RecoveryRestricted, true));
        }

        (await _client.GetAsync(ClientAppsPath)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private async Task ShouldListNothingAsync(string path)
    {
        var response = await _client.GetAsync(path);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("apps").GetArrayLength().ShouldBe(0);
    }

    private static async Task MakeDerivedAsync(bool restricted)
    {
        await using var context = TestDatabase.CreateContext();
        await context.OwnerSessions.ExecuteUpdateAsync(setters => setters
            .SetProperty(session => session.AuthMethod, OwnerAuthMethod.House)
            .SetProperty(session => session.RecoveryRestricted, restricted));
        await HouseSignInRows.SeedAsync(await context.OwnerSessions.Select(session => session.Id).SingleAsync(), DateTime.UtcNow);
    }
}
