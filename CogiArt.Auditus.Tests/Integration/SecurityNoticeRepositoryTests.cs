// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.OwnerNotifications;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Auditus.Api.Infrastructure.Repositories;
using CogiArt.Auditus.Tests.Application;
using CogiArt.Common.Api.Core.Notices;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// The library's security notices against the test database: every kind that is told is stored with its alert, two hand-overs of one id
/// at the same moment store it once, and the sweep deletes the old ones only. The sign-in log gets the row of a notice in the same save;
/// which kind of notice has which row is the table below, so a new kind of the library has to be entered there.
/// </summary>
[TestFixture]
public class SecurityNoticeRepositoryTests
{
    private const int SameMoment = 8;

    private static readonly DateTime Now = new(2026, 12, 25, 10, 0, 0, DateTimeKind.Utc);

    // Null: no row. A connected app and the passkeys have rows of their own; the kinds of the library's notice table are not taken.
    private static readonly IReadOnlyDictionary<OwnerSecurityNoticeKind, SignInEventKind?> RowOfNotice =
        new Dictionary<OwnerSecurityNoticeKind, SignInEventKind?>
        {
            [OwnerSecurityNoticeKind.AppConnected] = null,
            [OwnerSecurityNoticeKind.ConnectedToHouse] = SignInEventKind.ConnectedToHouse,
            [OwnerSecurityNoticeKind.AiAddressChanged] = SignInEventKind.HouseAiAddressChanged,
            [OwnerSecurityNoticeKind.HouseCredentialsChanged] = SignInEventKind.HouseCredentialsChanged,
            [OwnerSecurityNoticeKind.HouseUnreachable] = SignInEventKind.HouseUnreachable,
            [OwnerSecurityNoticeKind.HouseReachableAgain] = SignInEventKind.HouseReachableAgain,
            [OwnerSecurityNoticeKind.HouseLinkEnded] = SignInEventKind.HouseLinkEnded,
            [OwnerSecurityNoticeKind.HouseCredentialsNotNamed] = SignInEventKind.HouseCredentialsNotNamed,
            [OwnerSecurityNoticeKind.PasskeyAdded] = null,
            [OwnerSecurityNoticeKind.PasskeyRemoved] = null,
            [OwnerSecurityNoticeKind.ConversationRetentionShortened] = null,
            [OwnerSecurityNoticeKind.PasswordChanged] = null,
            [OwnerSecurityNoticeKind.AuthenticatorChanged] = null,
            [OwnerSecurityNoticeKind.RecoveryCodesRenewed] = null,
            [OwnerSecurityNoticeKind.EmergencyLinkCreated] = null,
            [OwnerSecurityNoticeKind.EmergencyLinkUsed] = null,
        };

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task Every_kind_that_is_told_is_stored_with_its_alert()
    {
        var kinds = Enum.GetValues<OwnerSecurityNoticeKind>()
            .Except([OwnerSecurityNoticeKind.AppConnected, .. LibraryTableNoticeKinds.All]).ToList();
        foreach (var kind in kinds)
        {
            await NoticeAsync(Guid.NewGuid(), kind, Now);
        }

        await using var check = TestDatabase.CreateContext();
        var notices = await check.OwnerSecurityNotices.AsNoTracking().ToListAsync();
        notices.Select(notice => notice.Kind).ShouldBe(kinds, ignoreOrder: true);
        var alerts = await check.OwnerNotificationEvents.AsNoTracking().ToListAsync();
        alerts.Select(alert => alert.SubjectKey).ShouldBe(notices.Select(notice => SecurityAlertKey.For(notice)), ignoreOrder: true);
        alerts.ShouldAllBe(alert => alert.Kind == OwnerNotificationKind.Security && alert.ResolvedUtc == null && alert.DueUtc == Now);
    }

    [Test]
    public void Every_kind_of_notice_is_in_the_table_of_rows() =>
        RowOfNotice.Keys.ShouldBe(Enum.GetValues<OwnerSecurityNoticeKind>(), ignoreOrder: true);

    [TestCaseSource(nameof(NoticeKinds))]
    public async Task A_stored_notice_has_the_row_of_its_kind_in_the_sign_in_log(OwnerSecurityNoticeKind kind)
    {
        var id = Guid.NewGuid();

        await NoticeAsync(id, kind, Now);

        await using var check = TestDatabase.CreateContext();
        var rows = await check.SignInEvents.AsNoTracking().ToListAsync();
        if (RowOfNotice[kind] is not { } expected)
        {
            rows.ShouldBeEmpty();
            return;
        }

        var row = rows.ShouldHaveSingleItem();
        row.Id.ShouldBe(id);
        row.Kind.ShouldBe(expected);
        row.OccurredUtc.ShouldBe(Now);
        row.Outcome.ShouldBe(SignInEventOutcome.Succeeded);
        row.Method.ShouldBeNull();
        row.Ip.ShouldBeNull();
        row.SessionId.ShouldBeNull();
        row.EffectiveUtc.ShouldBeNull();
        row.DevicePlatform.ShouldBe(DevicePlatform.Unknown);
        row.DeviceBrowser.ShouldBe(DeviceBrowser.Other);
    }

    // The notice has its own alert; the row of the log must not become a second one.
    [Test]
    public void The_row_of_a_notice_is_no_alert_of_the_log()
    {
        foreach (var kind in RowOfNotice.Values.OfType<SignInEventKind>())
        {
            foreach (var outcome in Enum.GetValues<SignInEventOutcome>())
            {
                SecurityAlertTriggers.IsAlert(kind, outcome).ShouldBeFalse($"{kind} {outcome}");
            }
        }
    }

    [Test]
    public async Task A_notice_whose_row_is_refused_is_not_stored_at_all()
    {
        try
        {
            await SignInKindCheck.ReplaceAsync($"kind <> {(int)SignInEventKind.HouseLinkEnded}");

            await Should.ThrowAsync<DbUpdateException>(
                () => NoticeAsync(Guid.NewGuid(), OwnerSecurityNoticeKind.HouseLinkEnded, Now));
        }
        finally
        {
            await SignInKindCheck.RestoreAsync();
        }

        await using var check = TestDatabase.CreateContext();
        (await check.OwnerSecurityNotices.CountAsync()).ShouldBe(0);
        (await check.OwnerNotificationEvents.CountAsync()).ShouldBe(0);
        (await check.SignInEvents.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task The_row_of_a_notice_does_not_move_the_moment_of_the_state_of_the_database()
    {
        await using var context = TestDatabase.CreateContext();
        context.SignInEvents.Add(new SignInEvent
        {
            Id = Guid.NewGuid(), OccurredUtc = Now.AddDays(-2), Kind = SignInEventKind.SignIn,
            Outcome = SignInEventOutcome.Succeeded, DevicePlatform = DevicePlatform.Unknown, DeviceBrowser = DeviceBrowser.Other,
        });
        await context.SaveChangesAsync();
        foreach (var kind in NoticeKinds().Where(kind => RowOfNotice[kind] is not null))
        {
            await NoticeAsync(Guid.NewGuid(), kind, Now.AddDays(-1));
        }

        var state = await context.ReadStateUtcAsync(Now, CancellationToken.None);

        state.ShouldBe(Now.AddDays(-2));
    }

    private static OwnerSecurityNoticeKind[] NoticeKinds() => Enum.GetValues<OwnerSecurityNoticeKind>();

    [Test]
    public async Task One_id_handed_over_many_times_at_once_is_stored_once()
    {
        var id = Guid.NewGuid();

        await Task.WhenAll(Enumerable.Range(0, SameMoment).Select(_ => NoticeAsync(id, OwnerSecurityNoticeKind.HouseLinkEnded, Now)));

        await using var check = TestDatabase.CreateContext();
        (await check.OwnerSecurityNotices.CountAsync()).ShouldBe(1);
        (await check.OwnerNotificationEvents.CountAsync()).ShouldBe(1);
        (await check.SignInEvents.CountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task The_sweep_deletes_only_the_notices_before_the_cut_off_and_the_read_goes_by_id()
    {
        var old = Guid.NewGuid();
        var recent = Guid.NewGuid();
        await NoticeAsync(old, OwnerSecurityNoticeKind.HouseUnreachable, Now.AddDays(-1));
        await NoticeAsync(recent, OwnerSecurityNoticeKind.HouseReachableAgain, Now);

        await using var context = TestDatabase.CreateContext();
        var repository = new SecurityAlertRepository(context);
        (await repository.DeleteNoticesBeforeAsync(Now, CancellationToken.None)).ShouldBe(1);

        (await repository.ListNoticesAsync([old, recent], CancellationToken.None)).Select(notice => notice.Id).ShouldBe([recent]);
    }

    private static async Task NoticeAsync(Guid id, OwnerSecurityNoticeKind kind, DateTime occurredUtc)
    {
        await using var context = TestDatabase.CreateContext();
        await new AuditusSecurityNotices(new SecurityAlertRepository(context)).NoticeAsync(id, kind, "Auditus", occurredUtc);
    }
}
