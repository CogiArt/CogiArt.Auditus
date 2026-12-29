// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.OwnerNotifications;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Repositories;
using CogiArt.Common.Api.Core.Notices;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// The library's security notices against the test database: every kind that is told is stored with its alert, two hand-overs of one id
/// at the same moment store it once, and the sweep deletes the old ones only.
/// </summary>
[TestFixture]
public class SecurityNoticeRepositoryTests
{
    private const int SameMoment = 8;

    private static readonly DateTime Now = new(2026, 12, 25, 10, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task Every_kind_that_is_told_is_stored_with_its_alert()
    {
        var kinds = Enum.GetValues<OwnerSecurityNoticeKind>().Where(kind => kind is not (
            OwnerSecurityNoticeKind.AppConnected or OwnerSecurityNoticeKind.ConversationRetentionShortened)).ToList();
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
    public async Task One_id_handed_over_many_times_at_once_is_stored_once()
    {
        var id = Guid.NewGuid();

        await Task.WhenAll(Enumerable.Range(0, SameMoment).Select(_ => NoticeAsync(id, OwnerSecurityNoticeKind.HouseLinkEnded, Now)));

        await using var check = TestDatabase.CreateContext();
        (await check.OwnerSecurityNotices.CountAsync()).ShouldBe(1);
        (await check.OwnerNotificationEvents.CountAsync()).ShouldBe(1);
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
