// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using NSubstitute;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>The own door closes for good only when the owner still gets in through the house and with an emergency link.</summary>
[TestFixture]
public class SignInHandOverCheckTests
{
    [TestCase(true, true, SignInHandOverReadiness.Ready)]
    [TestCase(true, false, SignInHandOverReadiness.HouseNotConfirmed)]
    [TestCase(false, true, SignInHandOverReadiness.NoEmergencyLink)]
    [TestCase(false, false, SignInHandOverReadiness.NoEmergencyLink)]
    public async Task Both_ways_in_have_to_work(bool emergencyLink, bool houseConfirms, SignInHandOverReadiness expected)
    {
        var sessions = Substitute.For<ISignInAppSessions>();
        sessions.AcceptsEmergencyLink.Returns(emergencyLink);
        var house = Substitute.For<IPairedHouse>();
        house.ConfirmsAsync(Arg.Any<CancellationToken>()).Returns(houseConfirms);

        (await new SignInHandOverCheck(sessions, house).CheckAsync(CancellationToken.None)).ShouldBe(expected);
    }
}
