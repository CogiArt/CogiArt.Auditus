// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Repositories;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Presentation.Security;
using Microsoft.AspNetCore.Http;
using CogiArt.Auditus.Tests.Integration;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The shared sign-in in the running application: every request of every session asks the library whether the session still holds, a
/// sign-out goes to the other app, and what the library reports about "signed out everywhere" there stands in the sign-in log.
/// </summary>
[TestFixture]
[NonParallelizable]
public class SharedSignInSessionsApiTests
{
    private const string SignedInPath = "/api/session/pending-changes";
    private const string LogoutPath = "/api/session/logout";
    private const string PasskeysPath = "/api/session/passkeys";
    private static readonly TimeSpan HouseWait = TimeSpan.FromSeconds(30);

    private AuditusApiFactory _factory = null!;
    private HttpClient _client = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.EndSessionsAsync();
        await TestDatabase.RemoveOwnerAsync();
        _factory = new AuditusApiFactory();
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

    [Test]
    public async Task A_derived_session_holds_while_its_sign_in_is_known()
    {
        await HouseSignInRows.SeedAsync(await MakeDerivedAsync(), DateTime.UtcNow);

        (await StatusAsync()).ShouldBe(HttpStatusCode.OK);
        (await IsRevokedAsync()).ShouldBeFalse();
    }

    [Test]
    public async Task A_derived_session_without_a_known_sign_in_ends_with_its_next_request()
    {
        await MakeDerivedAsync();

        (await StatusAsync()).ShouldBe(HttpStatusCode.Unauthorized);
        (await IsRevokedAsync()).ShouldBeTrue();
    }

    [Test]
    public async Task An_ended_connection_ends_the_derived_session()
    {
        await HouseSignInRows.SeedAsync(await MakeDerivedAsync(), DateTime.UtcNow, state: AppLinkLinkState.Revoked);

        (await StatusAsync()).ShouldBe(HttpStatusCode.Unauthorized);
        (await IsRevokedAsync()).ShouldBeTrue();
    }

    [Test]
    public async Task An_ended_connection_leaves_an_own_session()
    {
        await HouseSignInRows.SeedAsync(Guid.NewGuid(), DateTime.UtcNow, state: AppLinkLinkState.Revoked);

        (await StatusAsync()).ShouldBe(HttpStatusCode.OK);
        (await IsRevokedAsync()).ShouldBeFalse();
    }

    [Test]
    public async Task A_sign_out_of_a_derived_session_waits_for_the_other_app_while_it_is_unreachable()
    {
        await HouseSignInRows.SeedAsync(
            await MakeDerivedAsync(), DateTime.UtcNow, _factory.Services.GetRequiredService<AppLinkSecretProtector>());

        (await _client.PostAsync(LogoutPath, null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await IsRevokedAsync()).ShouldBeTrue();
        await using var context = TestDatabase.CreateContext();
        (await context.Set<SignInPendingSignOff>().CountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task A_sign_out_the_other_app_answers_with_204_succeeds_and_keeps_waiting_for_its_confirmation()
    {
        var house = new SignOffAtHouseHandler(HttpStatusCode.NoContent);
        await UseHouseAsync(house);
        house.Release();

        (await _client.PostAsync(LogoutPath, null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        house.Arrived.IsCompletedSuccessfully.ShouldBeTrue();
        (await IsRevokedAsync()).ShouldBeTrue();
        await using var context = TestDatabase.CreateContext();
        (await context.Set<SignInPendingSignOff>().CountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task A_sign_out_ends_the_session_here_before_the_other_app_answers_and_when_the_browser_gives_up()
    {
        var house = new SignOffAtHouseHandler();
        await UseHouseAsync(house);
        using var browser = new CancellationTokenSource();

        var signOut = _client.PostAsync(LogoutPath, null, browser.Token);
        await house.Arrived.WaitAsync(HouseWait);

        (await IsRevokedAsync()).ShouldBeTrue();
        await browser.CancelAsync();
        house.Release();
        await Should.ThrowAsync<OperationCanceledException>(() => signOut);
        (await IsRevokedAsync()).ShouldBeTrue();
    }

    [Test]
    public async Task After_the_hand_over_a_confirmed_session_from_the_other_app_cancels_the_announcement_and_the_waiting_passkey()
    {
        var (sessionId, trusted) = await HandedOverWithOpenRecoveryWayAsync();
        await HouseSignInRows.SeedAsync(sessionId, DateTime.UtcNow);

        var unconfirmed = await _client.DeleteAsync(SignedInPath);
        unconfirmed.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        unconfirmed.Headers.Contains(FreshSignInRequirement.ResponseHeaderName).ShouldBeTrue();
        await WithSessionsAsync(async sessions => (await sessions.ConfirmAtSourceAsync(sessionId, DateTime.UtcNow)).ShouldBeTrue());

        (await _client.DeleteAsync(SignedInPath)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await using var context = TestDatabase.CreateContext();
        (await context.PendingSecurityChanges.AnyAsync(PendingSecurityChange.OpenAt(DateTime.UtcNow))).ShouldBeFalse();
        (await context.OwnerPasskeys.Select(passkey => passkey.Id).ToListAsync()).ShouldBe([trusted]);
    }

    [Test]
    public async Task After_the_hand_over_a_restricted_session_from_the_other_app_cancels_removes_and_adds_nothing()
    {
        var (sessionId, trusted) = await HandedOverWithOpenRecoveryWayAsync();
        await HouseSignInRows.SeedAsync(sessionId, DateTime.UtcNow);
        await using (var context = TestDatabase.CreateContext())
        {
            await context.OwnerSessions.ExecuteUpdateAsync(setters => setters.SetProperty(session => session.RecoveryRestricted, true));
        }

        // Directly after the session opened (never confirmed), and again after the confirmation at the other app, where the recovery code
        // was used: it is not taken for a restricted session.
        await RecoveryWayIsRefusedAsync(trusted);
        await WithSessionsAsync(async sessions => (await sessions.ConfirmAtSourceAsync(sessionId, DateTime.UtcNow)).ShouldBeFalse());
        await RecoveryWayIsRefusedAsync(trusted);

        await using var after = TestDatabase.CreateContext();
        (await after.PendingSecurityChanges.CountAsync(PendingSecurityChange.OpenAt(DateTime.UtcNow))).ShouldBeGreaterThan(0);
        (await after.OwnerPasskeys.CountAsync()).ShouldBe(2);
    }

    private async Task RecoveryWayIsRefusedAsync(Guid trusted)
    {
        ShouldBeRestricted(await _client.DeleteAsync(SignedInPath));
        // Passkeys are open to a restricted session in principle (announced, waiting), behind a confirmation. This session can never be
        // confirmed, so the answer says that it is restricted and asks for none.
        ShouldBeRestricted(await _client.DeleteAsync($"{PasskeysPath}/{trusted}"));
        ShouldBeRestricted(await _client.PostAsync($"{PasskeysPath}/options", null));
    }

    [TestCase(OwnerAuthMethod.Passkey)]
    [TestCase(OwnerAuthMethod.PasswordRecoveryCode)]
    public async Task A_restricted_own_session_is_still_asked_to_confirm_on_the_passkey_routes(OwnerAuthMethod method)
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await context.OwnerSessions.ExecuteUpdateAsync(setters => setters
                .SetProperty(session => session.AuthMethod, method)
                .SetProperty(session => session.RecoveryRestricted, true)
                .SetProperty(session => session.AuthenticatedUtc, OwnerSession.NeverProvenUtc));
        }

        ShouldAskToConfirm(await _client.DeleteAsync($"{PasskeysPath}/{Guid.NewGuid()}"));
        ShouldAskToConfirm(await _client.PostAsync($"{PasskeysPath}/options", null));
    }

    [Test]
    public async Task An_unrestricted_session_from_the_other_app_is_still_asked_to_confirm()
    {
        var sessionId = await MakeDerivedAsync();
        await HouseSignInRows.SeedAsync(sessionId, DateTime.UtcNow);
        await using (var context = TestDatabase.CreateContext())
        {
            await context.OwnerSessions.ExecuteUpdateAsync(
                setters => setters.SetProperty(session => session.AuthenticatedUtc, OwnerSession.NeverProvenUtc));
        }

        ShouldAskToConfirm(await _client.DeleteAsync($"{PasskeysPath}/{Guid.NewGuid()}"));
        ShouldAskToConfirm(await _client.PostAsync($"{PasskeysPath}/options", null));
    }

    private static void ShouldBeRestricted(HttpResponseMessage answer)
    {
        answer.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        answer.Headers.GetValues(UnrestrictedSessionRequirement.ResponseHeaderName)
            .ShouldBe([UnrestrictedSessionRequirement.ResponseHeaderValue]);
        answer.Headers.Contains(FreshSignInRequirement.ResponseHeaderName).ShouldBeFalse();
    }

    private static void ShouldAskToConfirm(HttpResponseMessage answer)
    {
        answer.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        answer.Headers.GetValues(FreshSignInRequirement.ResponseHeaderName).ShouldBe([FreshSignInRequirement.ResponseHeaderValue]);
        answer.Headers.Contains(UnrestrictedSessionRequirement.ResponseHeaderName).ShouldBeFalse();
    }

    /// <summary>A handed over installation with a session from the other app that never confirmed itself, a trusted passkey whose
    /// removal is announced and a passkey still in its wait.</summary>
    private async Task<(Guid SessionId, Guid TrustedPasskeyId)> HandedOverWithOpenRecoveryWayAsync()
    {
        var sessionId = await MakeDerivedAsync();
        var now = DateTime.UtcNow;
        var trusted = Passkey(1, null);
        await using var context = TestDatabase.CreateContext();
        await context.OwnerSessions.ExecuteUpdateAsync(
            setters => setters.SetProperty(session => session.AuthenticatedUtc, OwnerSession.NeverProvenUtc));
        await context.OwnerAccounts.ExecuteUpdateAsync(setters => setters
            .SetProperty(owner => owner.OwnDoorMark, OwnDoorMarks.AtHouse)
            .SetProperty(owner => owner.MoveNumber, Guid.NewGuid()));
        context.OwnerPasskeys.AddRange(trusted, Passkey(2, now.AddHours(RecoveryRestrictionDefaults.WaitHours)));
        await context.SaveChangesAsync();
        await new PendingSecurityChangeRepository(context)
            .AnnounceAsync(SignInEventKind.PasskeyRemoved, trusted.Id, sessionId, now, CancellationToken.None);
        return (sessionId, trusted.Id);
    }

    private static OwnerPasskey Passkey(byte credential, DateTime? untrustedUntilUtc) => new()
    {
        Id = Guid.NewGuid(), OwnerId = SingleRowIds.OwnerAccount, CredentialId = [credential], PublicKey = [credential],
        Label = "test passkey", CreatedUtc = DateTime.UtcNow, UntrustedUntilUtc = untrustedUntilUtc,
    };

    private async Task UseHouseAsync(HttpMessageHandler house)
    {
        _client.Dispose();
        _factory.Dispose();
        await TestDatabase.EndSessionsAsync();
        await TestDatabase.RemoveOwnerAsync();
        _factory = new AuditusApiFactory(services => services
            .AddHttpClient(AppLinkHttpClientNames.SourceOfThisServer).ConfigurePrimaryHttpMessageHandler(() => house));
        _client = await _factory.CreateSignedInClientAsync();
        await HouseSignInRows.SeedAsync(
            await MakeDerivedAsync(), DateTime.UtcNow, _factory.Services.GetRequiredService<AppLinkSecretProtector>());
    }

    [Test]
    public async Task A_sign_out_without_a_session_is_answered_as_before()
    {
        using var client = _factory.CreateGuardedClient();

        (await client.PostAsync(LogoutPath, null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task Signed_out_everywhere_at_the_other_app_ends_the_own_session_and_is_an_alert()
    {
        await WithSessionsAsync(sessions => sessions.EndOwnOpenedUntilAsync(DateTime.UtcNow));

        (await IsRevokedAsync()).ShouldBeTrue();
        await LastEventShouldAlertAsync(SignInEventKind.SignOutEverywhere);
    }

    [Test]
    public async Task Own_sessions_that_stayed_open_are_an_alert()
    {
        await WithSessionsAsync(sessions => sessions.OwnSessionsKeptAsync(DateTime.UtcNow));

        (await IsRevokedAsync()).ShouldBeFalse();
        await LastEventShouldAlertAsync(SignInEventKind.OwnSessionsKept);
    }

    [TestCase(null, false)]
    [TestCase(OwnDoorMarks.MoveRunning, false)]
    [TestCase(OwnDoorMarks.AtHouse, true)]
    public async Task The_owner_comes_from_the_other_app_only_after_the_move(string? mark, bool expected)
    {
        await OwnerMoveMark.SetAsync(mark);

        await WithSessionsAsync(async sessions => (await sessions.OwnerComesFromHouseAsync(CancellationToken.None)).ShouldBe(expected));
    }

    // The library is told about every session, derived or own, and about that of an emergency link as a restricted one.
    [TestCase(OwnerAuthMethod.Password, false, false)]
    [TestCase(OwnerAuthMethod.Password, true, true)]
    [TestCase(OwnerAuthMethod.House, false, false)]
    [TestCase(OwnerAuthMethod.House, true, true)]
    [TestCase(OwnerAuthMethod.EmergencyLink, true, true)]
    [TestCase(OwnerAuthMethod.EmergencyLink, false, true)]
    public async Task The_current_session_is_named_with_its_restriction(
        OwnerAuthMethod method, bool recoveryRestricted, bool namedRestricted)
    {
        await using var context = TestDatabase.CreateContext();
        var row = await context.OwnerSessions.AsNoTracking().SingleAsync();
        var request = new DefaultHttpContext();
        request.Features.Set(new OwnerSessionFeature(new ValidatedOwnerSession(
            row.Id, row.AuthenticatedUtc, method, row.PasskeyVerifiedUtc, recoveryRestricted)));

        await WithSessionsAsync(async sessions =>
            (await sessions.CurrentSessionAsync(request, CancellationToken.None)).ShouldBe(new SignInAppSession(row.Id, namedRestricted)));
    }

    // An own session opened with a recovery code is never confirmed by the other app.
    [Test]
    public async Task An_own_session_restricted_to_the_recovery_way_is_never_confirmed_by_the_other_app()
    {
        await using var context = TestDatabase.CreateContext();
        await context.OwnerSessions.ExecuteUpdateAsync(setters => setters.SetProperty(session => session.RecoveryRestricted, true));
        var row = await context.OwnerSessions.AsNoTracking().SingleAsync();

        await WithSessionsAsync(async sessions => (await sessions.ConfirmAtSourceAsync(row.Id, DateTime.UtcNow)).ShouldBeFalse());
    }

    private async Task WithSessionsAsync(Func<ISignInAppSessions, Task> action)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<ISignInAppSessions>());
    }

    private async Task<HttpStatusCode> StatusAsync() => (await _client.GetAsync(SignedInPath)).StatusCode;

    private static async Task<Guid> MakeDerivedAsync()
    {
        await using var context = TestDatabase.CreateContext();
        await context.OwnerSessions.ExecuteUpdateAsync(setters => setters.SetProperty(session => session.AuthMethod, OwnerAuthMethod.House));
        return await context.OwnerSessions.Select(session => session.Id).SingleAsync();
    }

    private static async Task<bool> IsRevokedAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return (await context.OwnerSessions.AsNoTracking().SingleAsync()).RevokedUtc is not null;
    }

    private static async Task LastEventShouldAlertAsync(SignInEventKind kind)
    {
        await using var context = TestDatabase.CreateContext();
        var row = await context.SignInEvents.AsNoTracking().SingleAsync(entry => entry.Kind == kind);
        row.Method.ShouldBe(OwnerAuthMethod.House);
        row.SessionId.ShouldBeNull();
        SecurityAlertTriggers.IsAlert(row.Kind, row.Outcome).ShouldBeTrue();
    }
}
