// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Handlers;
using CogiArt.Auditus.Api.Application.Queries;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Presentation.Security;
using CogiArt.Auditus.Tests.Api;
using CogiArt.Auditus.Tests.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// The rules of the server-side sessions with a clock the test moves: the validation (unknown, revoked, idle and absolute end, an old
/// cookie without a session id), the throttled write of the last use, the freshness of fifteen minutes and its authorization handler,
/// and the handlers of the device list, the sign-out of one device and of every device. A derived session is never fresh by its sign-in,
/// ends no later than the moment given and keeps the recovery restriction it was opened with.
/// </summary>
[TestFixture]
public class OwnerSessionRulesTests
{
    private const long CredentialVersion = 3;

    private static readonly DateTimeOffset Start = new(2026, 12, 5, 8, 0, 0, TimeSpan.Zero);
    private static readonly SignInDevice Device = new(DevicePlatform.Android, DeviceBrowser.Chrome, null);

    private InMemoryOwnerSessionRepository _sessions = null!;
    private AdjustableTimeProvider _time = null!;
    private LogCapture _logs = null!;
    private InMemorySignInEventRepository _events = null!;

    [SetUp]
    public void SetUp()
    {
        _sessions = new InMemoryOwnerSessionRepository
        {
            StoredCredentialVersion = () => CredentialVersion,
            StoredHandedOver = () => true,
        };
        _time = new AdjustableTimeProvider(Start);
        _logs = new LogCapture();
        _events = new InMemorySignInEventRepository();
    }

    [Test]
    public async Task A_missing_or_unknown_session_id_is_refused()
    {
        await OpenAsync();

        (await ValidateAsync(null)).ShouldBeNull();
        (await ValidateAsync(string.Empty)).ShouldBeNull();
        (await ValidateAsync(OwnerSessionTokens.New().PlainToken)).ShouldBeNull();
    }

    [Test]
    public async Task A_valid_session_names_its_row_and_its_sign_in_time()
    {
        var token = await OpenAsync();

        var session = await ValidateAsync(token);

        session.ShouldNotBeNull();
        session.Id.ShouldBe(_sessions.Rows.Single().Id);
        session.AuthenticatedUtc.ShouldBe(Start.UtcDateTime);
    }

    [Test]
    public async Task A_revoked_session_is_refused_on_the_next_request()
    {
        var token = await OpenAsync();

        await new RevokeOwnerSessionCommandHandler(_sessions, _time, NewRecorder(), new CapturingLogger<RevokeOwnerSessionCommandHandler>(_logs))
            .Handle(new RevokeOwnerSessionCommand(_sessions.Rows.Single().Id, Device), CancellationToken.None);

        (await ValidateAsync(token)).ShouldBeNull();
        var row = _events.Rows.ShouldHaveSingleItem();
        row.Kind.ShouldBe(SignInEventKind.DeviceSignOut);
        row.Outcome.ShouldBe(SignInEventOutcome.Succeeded);
        row.Method.ShouldBeNull();
        row.SessionId.ShouldBe(_sessions.Rows.Single().Id);
    }

    [Test]
    public async Task Ending_a_session_that_is_not_active_writes_no_log_row()
    {
        await OpenAsync();
        var id = _sessions.Rows.Single().Id;
        var revoke = new RevokeOwnerSessionCommandHandler(_sessions, _time, NewRecorder(), new CapturingLogger<RevokeOwnerSessionCommandHandler>(_logs));
        await revoke.Handle(new RevokeOwnerSessionCommand(id, Device), CancellationToken.None);

        (await revoke.Handle(new RevokeOwnerSessionCommand(id, Device), CancellationToken.None)).ShouldBeFalse();
        (await revoke.Handle(new RevokeOwnerSessionCommand(Guid.NewGuid(), Device), CancellationToken.None)).ShouldBeFalse();
        await new SignOutOwnerCommandHandler(_sessions, _time, NewRecorder(), new CapturingLogger<SignOutOwnerCommandHandler>(_logs))
            .Handle(new SignOutOwnerCommand(id, Device), CancellationToken.None);

        _events.Rows.Count.ShouldBe(1);
    }

    [Test]
    public async Task The_idle_end_is_forty_eight_hours_after_the_last_use_and_an_end_equal_to_now_counts_as_ended()
    {
        var token = await OpenAsync();

        _time.Advance(TimeSpan.FromHours(OwnerSessionDefaults.IdleHours) - TimeSpan.FromTicks(1));
        (await ValidateAsync(token)).ShouldNotBeNull();
        _time.Advance(TimeSpan.FromHours(OwnerSessionDefaults.IdleHours));
        (await ValidateAsync(token)).ShouldBeNull();
    }

    [Test]
    public async Task The_absolute_end_wins_over_any_use()
    {
        var token = await OpenAsync();
        var end = Start.AddDays(OwnerSessionDefaults.AbsoluteDays);
        while (_time.GetUtcNow() < end - TimeSpan.FromHours(1))
        {
            _time.Advance(TimeSpan.FromHours(1));
            (await ValidateAsync(token)).ShouldNotBeNull();
        }

        _time.Advance(end - _time.GetUtcNow());

        (await ValidateAsync(token)).ShouldBeNull();
    }

    [Test]
    public async Task The_last_use_is_written_at_most_once_per_interval()
    {
        var token = await OpenAsync();

        await ValidateAsync(token);
        _time.Advance(TimeSpan.FromSeconds(OwnerSessionDefaults.TouchIntervalSeconds - 1));
        await ValidateAsync(token);
        _sessions.Touches.ShouldBe(0);

        _time.Advance(TimeSpan.FromSeconds(2));
        await ValidateAsync(token);
        await ValidateAsync(token);

        _sessions.Touches.ShouldBe(1);
        _sessions.Rows.Single().IdleExpiresUtc.ShouldBe(_time.GetUtcNow().UtcDateTime.AddHours(OwnerSessionDefaults.IdleHours));
    }

    [Test]
    public async Task Ten_sessions_are_kept_and_the_longest_unused_gives_way_to_the_eleventh()
    {
        for (var index = 0; index <= OwnerSessionDefaults.MaxActive; index++)
        {
            await OpenAsync();
            _time.Advance(TimeSpan.FromSeconds(1));
        }

        _sessions.Rows.Count(row => row.IsActiveAt(_time.GetUtcNow().UtcDateTime)).ShouldBe(OwnerSessionDefaults.MaxActive);
        _sessions.Rows[0].RevokedUtc.ShouldNotBeNull();
    }

    [TestCase(0, true)]
    [TestCase(OwnerSessionDefaults.FreshMinutes, true)]
    [TestCase(OwnerSessionDefaults.FreshMinutes + 1, false)]
    public void A_sign_in_is_fresh_for_fifteen_minutes(int minutesLater, bool fresh)
    {
        OwnerSession.IsFresh(Start.UtcDateTime, Start.UtcDateTime.AddMinutes(minutesLater)).ShouldBe(fresh);
    }

    [TestCase(OwnerSessionDefaults.FreshMinutes, true)]
    [TestCase(OwnerSessionDefaults.FreshMinutes + 1, false)]
    public async Task The_freshness_handler_needs_a_validated_session_signed_in_at_most_fifteen_minutes_ago(int minutesLater, bool met)
    {
        var context = new DefaultHttpContext();
        context.Features.Set(new OwnerSessionFeature(new ValidatedOwnerSession(Guid.NewGuid(), Start.UtcDateTime, OwnerAuthMethod.Password)));
        _time.Advance(TimeSpan.FromMinutes(minutesLater));

        (await AuthorizeFreshAsync(context)).ShouldBe(met);
        (await AuthorizeFreshAsync(new DefaultHttpContext())).ShouldBeFalse();
    }

    [Test]
    public async Task The_device_list_marks_the_asking_session_and_leaves_out_ended_ones()
    {
        await OpenAsync();
        await OpenAsync();
        await OpenAsync();
        var current = _sessions.Rows[1].Id;
        _sessions.Rows[2].RevokedUtc = Start.UtcDateTime;

        var list = await new ListOwnerSessionsQueryHandler(_sessions, _time).Handle(new ListOwnerSessionsQuery(current), CancellationToken.None);

        list.Count.ShouldBe(2);
        list.Single(item => item.Current).Id.ShouldBe(current);
        list.ShouldAllBe(item => item.Platform == Device.Platform && item.Browser == Device.Browser);
    }

    [Test]
    public async Task Signing_out_ends_only_the_named_session_and_everywhere_ends_them_all()
    {
        await OpenAsync();
        await OpenAsync();
        await OpenAsync();

        await new SignOutOwnerCommandHandler(_sessions, _time, NewRecorder(), new CapturingLogger<SignOutOwnerCommandHandler>(_logs))
            .Handle(new SignOutOwnerCommand(_sessions.Rows[0].Id, Device), CancellationToken.None);
        _sessions.Rows.Count(row => row.RevokedUtc is null).ShouldBe(2);

        await new SignOutEverywhereCommandHandler(_sessions, _time, NewRecorder(), new CapturingLogger<SignOutEverywhereCommandHandler>(_logs))
            .Handle(new SignOutEverywhereCommand(_sessions.Rows[1].Id, Device), CancellationToken.None);
        _sessions.Rows.ShouldAllBe(row => row.RevokedUtc != null);
        _events.Rows.Select(row => (row.Kind, row.SessionId)).ShouldBe(
            [(SignInEventKind.SignOut, _sessions.Rows[0].Id), (SignInEventKind.SignOutEverywhere, _sessions.Rows[1].Id)]);
        _events.Rows.ShouldAllBe(row => row.Outcome == SignInEventOutcome.Succeeded && row.Ip == Device.Ip
            && row.DevicePlatform == Device.Platform && row.DeviceBrowser == Device.Browser);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task A_derived_session_is_valid_and_never_fresh_by_its_sign_in(bool restricted)
    {
        var id = Guid.NewGuid();

        var opened = (await OpenDerivedAsync(id, Start.UtcDateTime.AddDays(1), restricted)).ShouldNotBeNull();

        opened.Id.ShouldBe(id);
        var session = (await ValidateAsync(opened.PlainToken)).ShouldNotBeNull();
        session.AuthMethod.ShouldBe(OwnerAuthMethod.House);
        session.PasskeyVerifiedUtc.ShouldBeNull();
        session.RecoveryRestricted.ShouldBe(restricted);
        var context = new DefaultHttpContext();
        context.Features.Set(new OwnerSessionFeature(session));
        (await AuthorizeFreshAsync(context)).ShouldBeFalse();
    }

    [Test]
    public async Task A_derived_session_ends_at_the_moment_given_whatever_the_use()
    {
        var end = Start.AddHours(2);
        var opened = (await OpenDerivedAsync(Guid.NewGuid(), end.UtcDateTime)).ShouldNotBeNull();
        var row = _sessions.Rows.Single();
        row.AbsoluteExpiresUtc.ShouldBe(end.UtcDateTime);
        row.IdleExpiresUtc.ShouldBe(end.UtcDateTime);

        _time.Advance(TimeSpan.FromHours(2) - TimeSpan.FromTicks(1));
        (await ValidateAsync(opened.PlainToken)).ShouldNotBeNull();
        _time.Advance(TimeSpan.FromTicks(1));

        (await ValidateAsync(opened.PlainToken)).ShouldBeNull();
    }

    [Test]
    public async Task A_later_end_never_lengthens_a_derived_session_beyond_an_own_one()
    {
        await OpenDerivedAsync(Guid.NewGuid(), Start.UtcDateTime.AddDays(OwnerSessionDefaults.AbsoluteDays + 1));

        var row = _sessions.Rows.Single();
        row.AbsoluteExpiresUtc.ShouldBe(Start.UtcDateTime.AddDays(OwnerSessionDefaults.AbsoluteDays));
        row.IdleExpiresUtc.ShouldBe(Start.UtcDateTime.AddHours(OwnerSessionDefaults.IdleHours));
    }

    [TestCase(0)]
    [TestCase(-1)]
    public async Task An_end_that_has_passed_opens_no_derived_session(int minutes)
    {
        (await OpenDerivedAsync(Guid.NewGuid(), Start.UtcDateTime.AddMinutes(minutes))).ShouldBeNull();

        _sessions.Rows.ShouldBeEmpty();
    }

    [Test]
    public async Task A_derived_session_finds_no_place_among_ten_own_ones_and_ends_none()
    {
        for (var index = 0; index < OwnerSessionDefaults.MaxActive; index++)
        {
            await OpenAsync();
        }

        (await OpenDerivedAsync(Guid.NewGuid(), Start.UtcDateTime.AddDays(1))).ShouldBeNull();

        _sessions.Rows.Count.ShouldBe(OwnerSessionDefaults.MaxActive);
        _sessions.Rows.ShouldAllBe(row => row.RevokedUtc == null);
    }

    private Task<OpenedOwnerSession?> OpenDerivedAsync(Guid id, DateTime endsAtLatestUtc, bool restricted = false) =>
        new DerivedOwnerSessionIssuer(_sessions, _time)
            .OpenAsync(id, CredentialVersion, endsAtLatestUtc, Device, restricted, CancellationToken.None);

    private async Task<string> OpenAsync() =>
        (await new OwnerSessionIssuer(_sessions, _time).OpenAsync(CredentialVersion, OwnerAuthMethod.Password, Device, null, false, CancellationToken.None))!
            .PlainToken;

    private SignInEventRecorder NewRecorder() => new(_events, _time, new CapturingLogger<SignInEventRecorder>(_logs));

    private Task<ValidatedOwnerSession?> ValidateAsync(string? token) =>
        new OwnerSessionValidator(_sessions, _time).ValidateAsync(token, CancellationToken.None);

    private async Task<bool> AuthorizeFreshAsync(HttpContext httpContext)
    {
        var requirement = new FreshSignInRequirement();
        var context = new AuthorizationHandlerContext([requirement], new System.Security.Claims.ClaimsPrincipal(), httpContext);
        await new FreshSignInHandler(_time).HandleAsync(context);
        return context.HasSucceeded;
    }
}
