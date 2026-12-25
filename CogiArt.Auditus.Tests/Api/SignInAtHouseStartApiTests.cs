// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.SignIn.Linked;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Auditus.Api.Presentation.Security;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Auditus.Tests.Application;
using CogiArt.Auditus.Tests.Integration;
using CogiArt.Common.Api.AppLink.SignIn;
using CogiArt.Common.Api.AppLink.SignIn.Emergency;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The real start of the application brings the marker file and the stored data together before the first request: a database from an
/// older backup is handed over, so its password opens nothing and no session of it lives.
/// </summary>
[TestFixture]
public class SignInAtHouseStartApiTests
{
    private const string Password = "start-check-api-password-3c8b";
    private const string NewPassword = "start-check-api-password-7e1f";
    private const string SetupPath = "/api/session/setup";
    private const string LoginPath = "/api/session/login";
    private const string SessionPath = "/api/session";
    private const string PasskeyOptionsPath = "/api/session/passkeys/options";
    // A link names the address of the installation, which a listener on a dynamic port has not.
    private const string FixedListener = "http://127.0.0.1:5080";

    private string _marker = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _marker = Path.GetTempFileName();
    }

    [TearDown]
    public async Task TearDown()
    {
        File.Delete(_marker);
        await using (var context = TestDatabase.CreateContext())
        {
            await context.Set<EmergencyLink>().ExecuteDeleteAsync();
        }

        await TestDatabase.RemoveOwnerAsync();
        await TestDatabase.ResetAsync();
    }

    [Test]
    public void The_application_does_not_start_with_an_empty_marker_file_and_no_owner() =>
        ShouldNotStart(SignInAtHouseStartCheck.UnreadableProblem);

    [Test]
    public async Task The_application_does_not_start_with_a_number_and_no_owner()
    {
        await File.WriteAllTextAsync(_marker, $"{Guid.NewGuid()}\n");

        ShouldNotStart(SignInAtHouseStartCheck.NotHandedOverProblem);
    }

    [Test]
    public async Task A_database_from_before_the_move_is_handed_over_at_the_start()
    {
        using (var before = new AuditusApiFactory())
        using (var setup = before.CreateGuardedClient())
        {
            (await setup.PostAsJsonAsync(SetupPath, new { password = Password })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        var number = Guid.NewGuid();
        await File.WriteAllTextAsync(_marker, $"{number}\n");

        long version;
        using (var factory = Start())
        using (var client = factory.CreateGuardedClient())
        {
            (await client.PostAsJsonAsync(LoginPath, new { password = Password })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
            await using var context = TestDatabase.CreateContext();
            var owner = await context.OwnerAccounts.AsNoTracking().SingleAsync();
            (owner.OwnDoorMark, owner.MoveNumber, owner.PasswordHash).ShouldBe((OwnDoorMarks.AtHouse, (Guid?)number, string.Empty));
            (await context.OwnerSessions.CountAsync(session => session.RevokedUtc == null)).ShouldBe(0);
            version = owner.CredentialVersion;
        }

        using var again = Start();
        using var second = again.CreateGuardedClient();
        (await ActingSession.VersionAsync()).ShouldBe(version);
    }

    [Test]
    public async Task After_the_hand_over_at_the_start_an_emergency_link_opens_a_restricted_session()
    {
        using (var before = new AuditusApiFactory())
        using (var setup = before.CreateGuardedClient())
        {
            (await setup.PostAsJsonAsync(SetupPath, new { password = Password })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        await File.WriteAllTextAsync(_marker, $"{Guid.NewGuid()}\n");
        using var factory = new AuditusApiFactory(
            services => services.AddScoped(provider => ActivatorUtilities.CreateInstance<SignInAtHouseStartCheck>(provider, _marker)),
            settings: new Dictionary<string, string?> { [WebHostDefaults.ServerUrlsKey] = FixedListener });
        using var client = factory.CreateGuardedClient();

        (await client.PostAsJsonAsync(LoginPath, new { password = Password })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        await using (var context = TestDatabase.CreateContext())
        {
            (await context.OwnerAccounts.AsNoTracking().SingleAsync()).OwnDoorMark.ShouldBe(OwnDoorMarks.AtHouse);
        }

        var value = await CreateLinkAsync(factory.Services);
        (await client.PostAsJsonAsync("/" + SignInRoutes.Once, new { value })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var session = JsonDocument.Parse(await client.GetStringAsync(SessionPath)).RootElement;
        session.GetProperty("signedInVia").GetString().ShouldBe(nameof(OwnerAuthMethod.EmergencyLink));
        var cancel = await client.DeleteAsync("/api/session/pending-changes");
        cancel.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        cancel.Headers.Contains(UnrestrictedSessionRequirement.ResponseHeaderName).ShouldBeTrue();
        // Passkeys are refused for the missing confirmation, which an emergency session never gets.
        foreach (var refused in new[]
        {
            await client.PostAsync(PasskeyOptionsPath, null),
            await client.DeleteAsync($"/api/session/passkeys/{Guid.NewGuid()}"),
        })
        {
            refused.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            refused.Headers.Contains(FreshSignInRequirement.ResponseHeaderName).ShouldBeTrue();
        }

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await using var context = TestDatabase.CreateContext();
            var emergency = await context.OwnerSessions.AsNoTracking().SingleAsync(row => row.RevokedUtc == null);
            var sessions = scope.ServiceProvider.GetRequiredService<ISignInAppSessions>();
            (await sessions.ConfirmAtSourceAsync(emergency.Id, DateTime.UtcNow)).ShouldBeFalse();
        }

        await using var check = TestDatabase.CreateContext();
        var opened = await check.OwnerSessions.AsNoTracking().SingleAsync(row => row.RevokedUtc == null);
        (opened.AuthMethod, opened.RecoveryRestricted).ShouldBe((OwnerAuthMethod.EmergencyLink, true));
        var logged = await check.SignInEvents.AsNoTracking()
            .Where(row => row.Method == OwnerAuthMethod.EmergencyLink)
            .Select(row => new { row.Kind, row.Outcome })
            .ToListAsync();
        logged.ShouldBe(
            [
                new { Kind = SignInEventKind.EmergencyLinkCreated, Outcome = SignInEventOutcome.Succeeded },
                new { Kind = SignInEventKind.SignIn, Outcome = SignInEventOutcome.Succeeded },
            ],
            ignoreOrder: true);
    }

    [Test]
    public async Task A_link_refused_while_the_door_is_the_own_one_works_after_the_hand_over()
    {
        using var factory = new AuditusApiFactory(
            settings: new Dictionary<string, string?> { [WebHostDefaults.ServerUrlsKey] = FixedListener });
        (await factory.CreateSignedInClientAsync()).Dispose();
        await OwnerMoveMark.SetAsync(OwnDoorMarks.AtHouse);
        var value = await CreateLinkAsync(factory.Services);
        await OwnerMoveMark.SetAsync(null);
        using var client = factory.CreateGuardedClient();

        (await client.PostAsJsonAsync("/" + SignInRoutes.Once, new { value })).IsSuccessStatusCode.ShouldBeFalse();
        await using (var context = TestDatabase.CreateContext())
        {
            (await context.Set<EmergencyLink>().AsNoTracking().SingleAsync()).UsedUtc.ShouldBeNull();
        }

        await OwnerMoveMark.SetAsync(OwnDoorMarks.AtHouse);

        (await client.PostAsJsonAsync("/" + SignInRoutes.Once, new { value })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    // The refusal after the claim: the door changes back between the library's claim and the session of this app.
    [Test]
    public async Task A_link_claimed_for_a_session_that_is_then_refused_is_open_again()
    {
        var interruption = new ClaimInterruption();
        using var factory = new AuditusApiFactory(
            services => services.AddScoped<IEmergencyLinkAppRepository>(provider => new InterruptedClaimRepository(
                ActivatorUtilities.CreateInstance<EmergencyLinkAppRepository<AuditusDbContext>>(provider), interruption)),
            settings: new Dictionary<string, string?> { [WebHostDefaults.ServerUrlsKey] = FixedListener });
        (await factory.CreateSignedInClientAsync()).Dispose();
        await OwnerMoveMark.SetAsync(OwnDoorMarks.AtHouse);
        var value = await CreateLinkAsync(factory.Services);
        using var client = factory.CreateGuardedClient();
        DateTime? usedAtClaim = null;
        interruption.AfterClaim = async () =>
        {
            await using var context = TestDatabase.CreateContext();
            usedAtClaim = (await context.Set<EmergencyLink>().AsNoTracking().SingleAsync()).UsedUtc;
            await OwnerMoveMark.SetAsync(null);
        };

        (await client.PostAsJsonAsync("/" + SignInRoutes.Once, new { value })).IsSuccessStatusCode.ShouldBeFalse();

        usedAtClaim.ShouldNotBeNull();
        await using (var context = TestDatabase.CreateContext())
        {
            var link = await context.Set<EmergencyLink>().AsNoTracking().SingleAsync();
            (link.UsedUtc, link.SessionId, link.InvalidatedUtc).ShouldBe(((DateTime?)null, (Guid?)null, (DateTime?)null));
            (await context.OwnerSessions.CountAsync(row => row.AuthMethod == OwnerAuthMethod.EmergencyLink)).ShouldBe(0);
        }

        await OwnerMoveMark.SetAsync(OwnDoorMarks.AtHouse);

        (await client.PostAsJsonAsync("/" + SignInRoutes.Once, new { value })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    // What the library's --emergency-link does; the command itself writes to a terminal only, which a test run has not.
    private static async Task<string> CreateLinkAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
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
    public async Task A_release_without_an_emergency_link_does_not_hand_an_older_database_over_and_does_not_open_it()
    {
        using (var before = new AuditusApiFactory())
        using (var setup = before.CreateGuardedClient())
        {
            (await setup.PostAsJsonAsync(SetupPath, new { password = Password })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        await File.WriteAllTextAsync(_marker, $"{Guid.NewGuid()}\n");
        using var factory = new AuditusApiFactory(services => services.AddScoped(
            provider => ActivatorUtilities.CreateInstance<SignInAtHouseStartCheck>(provider, HandOverChecks.Of(emergencyLink: false), _marker)));

        Should.Throw<Exception>(() => factory.CreateClient()).ToString().ShouldContain(SignInAtHouseStartCheck.NoEmergencyLinkProblem);

        await using var context = TestDatabase.CreateContext();
        var owner = await context.OwnerAccounts.AsNoTracking().SingleAsync();
        owner.OwnDoorMark.ShouldBeNull();
        owner.PasswordHash.ShouldNotBeEmpty();
    }

    [Test]
    public async Task An_older_database_taken_back_is_not_handed_over_while_the_file_is_still_there()
    {
        using (var before = new AuditusApiFactory())
        using (var setup = before.CreateGuardedClient())
        {
            (await setup.PostAsJsonAsync(SetupPath, new { password = Password })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        var number = Guid.NewGuid();
        await File.WriteAllTextAsync(_marker, $"{number}\n");
        (await TakeBackAsync()).ShouldBe(OwnerMoveBack.Done);

        using var factory = Start();
        using var client = factory.CreateGuardedClient();
        (await client.PostAsJsonAsync(SetupPath, new { password = NewPassword })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        using var restarted = Start();
        using var again = restarted.CreateGuardedClient();
        (await again.PostAsJsonAsync(LoginPath, new { password = NewPassword })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await using var check = TestDatabase.CreateContext();
        (await check.OwnerAccounts.AsNoTracking().SingleAsync()).OwnDoorMark.ShouldBeNull();
    }

    [Test]
    public async Task A_start_between_the_fresh_number_and_the_way_back_keeps_the_door_closed()
    {
        using (var before = new AuditusApiFactory())
        using (var setup = before.CreateGuardedClient())
        {
            (await setup.PostAsJsonAsync(SetupPath, new { password = Password })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        (await TakeBackAsync()).ShouldBe(OwnerMoveBack.MarkerUnreadable);
        var fresh = Guid.NewGuid();
        await File.WriteAllTextAsync(_marker, $"{fresh}\n");

        using (var between = Start())
        using (var client = between.CreateGuardedClient())
        {
            (await client.PostAsJsonAsync(LoginPath, new { password = Password })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        (await TakeBackAsync()).ShouldBe(OwnerMoveBack.Done);
        await using var check = TestDatabase.CreateContext();
        (await check.OwnerAccounts.CountAsync()).ShouldBe(0);
        (await check.OwnerMovesUsed.AsNoTracking().SingleAsync()).Number.ShouldBe(fresh);
    }

    private async Task<OwnerMoveBack> TakeBackAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await new OwnerMove(context).TakeBackAsync(MoveMarkerReader.Read(_marker), () => true, DateTime.UtcNow, CancellationToken.None);
    }

    private AuditusApiFactory Start() => new(services => services.AddScoped(
        provider => ActivatorUtilities.CreateInstance<SignInAtHouseStartCheck>(provider, HandOverChecks.Of(), _marker)));

    private void ShouldNotStart(string problem)
    {
        using var factory = Start();

        Should.Throw<Exception>(() => factory.CreateClient()).ToString().ShouldContain(problem);
    }
}
