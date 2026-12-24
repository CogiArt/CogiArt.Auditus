// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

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
