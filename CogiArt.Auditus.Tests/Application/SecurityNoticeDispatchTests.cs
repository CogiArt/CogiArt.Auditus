// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Application.OwnerNotifications;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Infrastructure.Time;
using CogiArt.Auditus.Tests.Infrastructure;
using CogiArt.Common.Api.Core.Notices;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// A security notice of the library from the hand-over to the message: stored at once as an open alert, sent once and on its own, kept
/// without a recipient, and told to the old recipient before that one changes.
/// </summary>
[TestFixture]
public class SecurityNoticeDispatchTests
{
    private const string House = "Auditus";
    private const string Language = "de";
    private const int WarningSeconds = 30;

    private static readonly DateTimeOffset Start = new(2026, 12, 25, 10, 0, 0, TimeSpan.Zero);

    private InMemoryOwnerNotificationDispatchStore _store = null!;
    private InMemorySignInEventRepository _signIns = null!;
    private ScriptedOwnerNotificationChannel _channel = null!;
    private ManualTimeProvider _time = null!;
    private AuditusClock _clock = null!;

    private DateTime Now => _time.GetUtcNow().UtcDateTime;

    [SetUp]
    public void SetUp()
    {
        _store = new InMemoryOwnerNotificationDispatchStore("protected-token-blob", 4711004711);
        _signIns = new InMemorySignInEventRepository();
        _channel = new ScriptedOwnerNotificationChannel();
        _time = new ManualTimeProvider(Start);
        _clock = new AuditusClock(_time, Options.Create(new AuditusOptions { TimeZoneId = "Europe/Zurich" }));
    }

    [Test]
    public async Task A_notice_is_open_when_the_hand_over_returns_and_goes_once()
    {
        await NoticeAsync(Guid.NewGuid(), OwnerSecurityNoticeKind.HouseCredentialsChanged, Now);

        var alert = _store.Rows.ShouldHaveSingleItem();
        (alert.Kind, alert.ReportedUtc, alert.ResolvedUtc).ShouldBe((OwnerNotificationKind.Security, null, null));

        await DispatchAsync();
        await DispatchAsync();

        _channel.Texts.ShouldBe([Expected(OwnerSecurityNoticeKind.HouseCredentialsChanged, Now)]);
    }

    [Test]
    public async Task A_notice_is_told_with_its_own_text_although_the_sign_in_log_holds_a_row_with_its_id()
    {
        var id = Guid.NewGuid();
        await NoticeAsync(id, OwnerSecurityNoticeKind.HouseLinkEnded, Now);
        var row = SignInNoticeRows.For(_store.Notices.Single()).ShouldNotBeNull();
        await _signIns.AddAsync(row, CancellationToken.None);

        await DispatchAsync();

        _channel.Texts.ShouldBe([Expected(OwnerSecurityNoticeKind.HouseLinkEnded, Now)]);
    }

    [Test]
    public async Task The_same_id_is_told_once_also_after_the_message()
    {
        var id = Guid.NewGuid();
        await NoticeAsync(id, OwnerSecurityNoticeKind.HouseLinkEnded, Now);
        await NoticeAsync(id, OwnerSecurityNoticeKind.HouseLinkEnded, Now);
        await DispatchAsync();
        await NoticeAsync(id, OwnerSecurityNoticeKind.HouseLinkEnded, Now);
        await DispatchAsync();

        _channel.Texts.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_connected_app_is_told_by_the_sign_in_log_and_not_a_second_time()
    {
        await NoticeAsync(Guid.NewGuid(), OwnerSecurityNoticeKind.AppConnected, Now);

        _store.Rows.ShouldBeEmpty();
        _store.Notices.ShouldBeEmpty();
        SecurityAlertTriggers.IsAlert(SignInEventKind.AppConnected, SignInEventOutcome.Succeeded).ShouldBeTrue();
    }

    [TestCaseSource(typeof(LibraryTableNoticeKinds), nameof(LibraryTableNoticeKinds.All))]
    [TestCase((OwnerSecurityNoticeKind)999)]
    public async Task A_kind_without_a_text_is_taken_and_not_stored(OwnerSecurityNoticeKind kind)
    {
        await NoticeAsync(Guid.NewGuid(), kind, Now);

        _store.Rows.ShouldBeEmpty();
        _store.Notices.ShouldBeEmpty();
    }

    [Test]
    public async Task Old_notices_wait_for_a_recipient_and_then_go_one_by_one()
    {
        var chat = _store.Setting.ChatId;
        _store.Setting.ChatId = null;
        var first = Now.AddHours(-SecurityAlertRules.MaxAgeHours - 2);
        await NoticeAsync(Guid.NewGuid(), OwnerSecurityNoticeKind.HouseUnreachable, first);
        await NoticeAsync(Guid.NewGuid(), OwnerSecurityNoticeKind.HouseReachableAgain, first.AddHours(1));
        await DispatchAsync();
        _channel.Texts.ShouldBeEmpty();

        _store.Setting.ChatId = chat;
        await DispatchAsync();

        _channel.Texts.ShouldBe(
        [
            Expected(OwnerSecurityNoticeKind.HouseUnreachable, first),
            Expected(OwnerSecurityNoticeKind.HouseReachableAgain, first.AddHours(1)),
        ]);
    }

    [Test]
    public async Task The_old_recipient_still_gets_an_open_notice_before_it_changes()
    {
        await NoticeAsync(Guid.NewGuid(), OwnerSecurityNoticeKind.AiAddressChanged, Now);

        await Dispatcher().WarnBeforeRecipientChangeAsync(_time.GetUtcNow().AddSeconds(WarningSeconds), CancellationToken.None);

        _channel.Texts.ShouldBe([Expected(OwnerSecurityNoticeKind.AiAddressChanged, Now)]);
    }

    [Test]
    public async Task An_alert_whose_notice_is_gone_is_dropped()
    {
        await NoticeAsync(Guid.NewGuid(), OwnerSecurityNoticeKind.HouseLinkEnded, Now);
        _store.Notices.Clear();

        await DispatchAsync();

        _channel.Texts.ShouldBeEmpty();
        _store.Rows.Single().ResolvedUtc.ShouldNotBeNull();
    }

    [Test]
    public void The_key_of_a_notice_names_its_own_group_and_its_id()
    {
        var notice = new OwnerSecurityNotice { Id = Guid.NewGuid() };

        var key = SecurityAlertKey.For(notice);

        key.Length.ShouldBeLessThanOrEqualTo(FieldLimits.NotificationSubjectKeyLength);
        SecurityAlertKey.GroupOf(key).ShouldBe(SecurityAlertKey.NoticePrefix);
        SecurityAlertKey.LimitOf(SecurityAlertKey.NoticePrefix).ShouldBe(SecurityAlertRules.MaxNoticeAlertsPerWindow);
        SecurityAlertKey.TryReadId(key, out var id).ShouldBeTrue();
        id.ShouldBe(notice.Id);
    }

    private Task NoticeAsync(Guid id, OwnerSecurityNoticeKind kind, DateTime occurredUtc) =>
        new AuditusSecurityNotices(_store).NoticeAsync(id, kind, House, occurredUtc);

    private Task DispatchAsync() => Dispatcher().DispatchSecurityAsync(CancellationToken.None);

    private string Expected(OwnerSecurityNoticeKind kind, DateTime occurredUtc) =>
        OwnerNotificationTemplates.RenderNotice(kind, House, _clock.GetLocalTime(occurredUtc), Language).Value;

    private OwnerNotificationDispatcher Dispatcher() =>
        new(
            _store,
            _store,
            _store,
            _signIns,
            new InMemoryOwnerAccountRepository(new InMemoryOwnerSessionRepository()),
            Options.Create(new DeploymentOptions()),
            _channel,
            _clock,
            _time,
            new OwnerNotificationTestGate(_time),
            NullLogger<OwnerNotificationDispatcher>.Instance);
}
