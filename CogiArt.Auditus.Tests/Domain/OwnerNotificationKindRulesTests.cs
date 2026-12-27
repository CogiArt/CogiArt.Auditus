// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Services;
using Shouldly;

namespace CogiArt.Auditus.Tests.Domain;

/// <summary>
/// Which notification kinds wait for the quiet hours and the cap. The four situations follow the schedule, the security alert does not;
/// an unknown value follows it, so a later kind can never slip past the cap by being forgotten here.
/// </summary>
[TestFixture]
public class OwnerNotificationKindRulesTests
{
    private const int UnknownKindValue = 999;

    [TestCaseSource(nameof(Situations))]
    public void Every_situation_follows_the_schedule(OwnerNotificationKind kind)
    {
        OwnerNotificationKindRules.FollowsSchedule(kind).ShouldBeTrue();
        OwnerNotificationKindRules.IsSecurityAlert(kind).ShouldBeFalse();
    }

    [Test]
    public void The_security_alert_goes_apart_from_the_schedule()
    {
        OwnerNotificationKindRules.FollowsSchedule(OwnerNotificationKind.Security).ShouldBeFalse();
        OwnerNotificationKindRules.IsSecurityAlert(OwnerNotificationKind.Security).ShouldBeTrue();
    }

    [Test]
    public void An_unknown_kind_follows_the_schedule()
    {
        OwnerNotificationKindRules.FollowsSchedule((OwnerNotificationKind)UnknownKindValue).ShouldBeTrue();
    }

    [Test]
    public void The_six_kinds_exist_with_their_numbers()
    {
        ((int)OwnerNotificationKind.DeadlineSoon).ShouldBe(0);
        ((int)OwnerNotificationKind.SignInLost).ShouldBe(1);
        ((int)OwnerNotificationKind.BudgetUsedUp).ShouldBe(2);
        ((int)OwnerNotificationKind.FetchFailing).ShouldBe(3);
        ((int)OwnerNotificationKind.Security).ShouldBe(4);
        ((int)OwnerNotificationKind.SharedAiPaused).ShouldBe(5);
        Enum.GetValues<OwnerNotificationKind>().Length.ShouldBe(6);
    }

    private static IEnumerable<OwnerNotificationKind> Situations() =>
        Enum.GetValues<OwnerNotificationKind>().Where(kind => kind != OwnerNotificationKind.Security);
}
