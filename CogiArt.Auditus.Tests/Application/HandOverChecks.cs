// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using NSubstitute;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>The condition of the hand-over with given answers, for tests that need another one than this release gives.</summary>
internal static class HandOverChecks
{
    /// <param name="emergencyLink">Whether the release opens a session with an emergency link</param>
    /// <param name="house">The app that takes the sign-in over; one that confirms when left out</param>
    internal static SignInHandOverCheck Of(bool emergencyLink = true, IPairedHouse? house = null)
    {
        var sessions = Substitute.For<ISignInAppSessions>();
        sessions.AcceptsEmergencyLink.Returns(emergencyLink);
        return new SignInHandOverCheck(sessions, house ?? House(confirms: true));
    }

    /// <param name="confirms">Whether the app confirms the connection</param>
    internal static IPairedHouse House(bool confirms)
    {
        var house = Substitute.For<IPairedHouse>();
        house.ConfirmsAsync(Arg.Any<CancellationToken>()).Returns(confirms);
        return house;
    }
}
