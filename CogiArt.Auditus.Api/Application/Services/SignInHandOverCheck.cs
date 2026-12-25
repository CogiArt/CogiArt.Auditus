// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Common.Api.AppLink.SignIn.Linked;

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>
/// The condition for closing the own door for good (<see cref="Domain.Constants.OwnDoorMarks.AtHouse"/>): the owner must still get in
/// afterwards, through the house and, when the house does not answer, with an emergency link. Whatever writes that mark asks here first;
/// the start that brings an older database to it asks for the emergency link only, because the house may not run yet.
/// </summary>
/// <param name="sessions">Tells whether this release opens a session with an emergency link</param>
/// <param name="house">The app that takes the sign-in over</param>
public sealed class SignInHandOverCheck(ISignInAppSessions sessions, IPairedHouse house)
{
    /// <summary>Whether this release opens a session with an emergency link; asks nobody.</summary>
    public bool AcceptsEmergencyLink => sessions.AcceptsEmergencyLink;

    /// <param name="cancellationToken">Cancels the question to the house</param>
    public async Task<SignInHandOverReadiness> CheckAsync(CancellationToken cancellationToken)
    {
        if (!AcceptsEmergencyLink)
        {
            return SignInHandOverReadiness.NoEmergencyLink;
        }

        return await house.ConfirmsAsync(cancellationToken) ? SignInHandOverReadiness.Ready : SignInHandOverReadiness.HouseNotConfirmed;
    }
}
