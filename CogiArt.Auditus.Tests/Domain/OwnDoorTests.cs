// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;
using Shouldly;

namespace CogiArt.Auditus.Tests.Domain;

[TestFixture]
public class OwnDoorTests
{
    [Test]
    public void The_door_is_open_without_a_mark() => OwnDoor.IsOpen(new OwnerAccount()).ShouldBeTrue();

    [TestCase("closed")]
    [TestCase("a value this version does not know")]
    [TestCase("")]
    [TestCase(" ")]
    public void Any_stored_value_closes_the_door(string mark) =>
        OwnDoor.IsOpen(new OwnerAccount { OwnDoorMark = mark }).ShouldBeFalse();

    [TestCase(null, true, true)]
    [TestCase(OwnDoorMarks.MoveRunning, false, false)]
    [TestCase(OwnDoorMarks.AtHouse, false, true)]
    [TestCase("a value this version does not know", false, true)]
    public void A_running_move_opens_no_session_and_every_other_mark_only_one_of_a_passkey(string? mark, bool byPassword, bool byPasskey)
    {
        var owner = new OwnerAccount { OwnDoorMark = mark };

        OwnDoor.AllowsNewSession(owner, OwnerAuthMethod.Password).ShouldBe(byPassword);
        OwnDoor.AllowsNewSession(owner, OwnerAuthMethod.Passkey).ShouldBe(byPasskey);
    }

    [TestCase(null)]
    [TestCase(OwnDoorMarks.AtHouse)]
    public void A_session_from_outside_is_never_opened_or_let_change_access_here(string? mark)
    {
        var owner = new OwnerAccount { OwnDoorMark = mark };

        foreach (var method in new[] { OwnerAuthMethod.House, OwnerAuthMethod.EmergencyLink })
        {
            OwnDoor.AllowsNewSession(owner, method).ShouldBeFalse();
            OwnDoor.IsOpen(owner, method).ShouldBeFalse();
        }
    }

    [Test]
    public void Only_the_at_house_mark_says_that_the_sign_in_was_handed_over()
    {
        OwnDoor.IsHandedOver(new OwnerAccount { OwnDoorMark = OwnDoorMarks.AtHouse }).ShouldBeTrue();
        OwnDoor.IsHandedOver(new OwnerAccount()).ShouldBeFalse();
        OwnDoor.IsHandedOver(new OwnerAccount { OwnDoorMark = OwnDoorMarks.MoveRunning }).ShouldBeFalse();
    }

    [TestCase(null, false)]
    [TestCase(OwnDoorMarks.MoveRunning, true)]
    [TestCase(OwnDoorMarks.AtHouse, false)]
    [TestCase("Move-Running", false)]
    public void Only_the_mark_of_a_running_move_says_that_one_runs(string? mark, bool moving) =>
        OwnDoor.IsMoving(new OwnerAccount { OwnDoorMark = mark }).ShouldBe(moving);

    [Test]
    public void The_app_is_a_way_in_only_with_the_app_set_up_and_an_open_door()
    {
        var owner = new OwnerAccount { ProtectedTotpSecret = "protected", TotpEnrolledUtc = DateTime.UnixEpoch };

        OwnDoor.AppIsWayIn(owner).ShouldBeTrue();
        OwnDoor.AppIsWayIn(new OwnerAccount()).ShouldBeFalse();
        OwnDoor.AppIsWayIn(null).ShouldBeFalse();
        owner.OwnDoorMark = "closed";
        OwnDoor.AppIsWayIn(owner).ShouldBeFalse();
    }

    [Test]
    public void The_setup_is_possible_only_without_an_owner_row()
    {
        OwnDoor.AllowsSetup(null).ShouldBeTrue();
        OwnDoor.AllowsSetup(new OwnerAccount()).ShouldBeFalse();
        OwnDoor.AllowsSetup(new OwnerAccount { OwnDoorMark = "closed" }).ShouldBeFalse();
    }
}
