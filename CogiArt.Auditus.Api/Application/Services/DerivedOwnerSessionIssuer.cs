// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>
/// Opens a derived session: the owner signed in at the app that handles the sign-in of this installation, not here. Unlike a session of
/// <see cref="OwnerSessionIssuer"/> it is never fresh by its sign-in and counts as proved by no passkey, it ends no later than the session
/// it comes from, and it pushes out derived sessions only. Nothing calls it yet.
/// </summary>
/// <param name="sessions">Stores the new session</param>
/// <param name="time">The time of the sign-in</param>
public sealed class DerivedOwnerSessionIssuer(IOwnerSessionRepository sessions, TimeProvider time)
{
    /// <param name="id">The row id of the new session</param>
    /// <param name="verifiedCredentialVersion">The credential version of the owner row the sign-in was checked against</param>
    /// <param name="endsAtLatestUtc">The end of the session this one comes from</param>
    /// <param name="device">The device and address of the sign-in</param>
    /// <param name="recoveryRestricted">True when the session this one comes from is restricted to a recovery way</param>
    /// <returns>The row id and the session id for the cookie, or null when the given end has passed, no owner exists, the credential
    /// version changed meanwhile or own sessions take every place</returns>
    public async Task<OpenedOwnerSession?> OpenAsync(
        Guid id,
        long verifiedCredentialVersion,
        DateTime endsAtLatestUtc,
        SignInDevice device,
        bool recoveryRestricted,
        CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        if (endsAtLatestUtc <= now)
        {
            return null;
        }

        var token = OwnerSessionTokens.New();
        var session = new OwnerSession
        {
            Id = id,
            OwnerId = SingleRowIds.OwnerAccount,
            TokenHash = token.Hash,
            AuthMethod = OwnerAuthMethod.House,
            CreatedUtc = now,
            LastSeenUtc = now,
            AuthenticatedUtc = OwnerSession.NeverProvenUtc,
            RecoveryRestricted = recoveryRestricted,
            IdleExpiresUtc = Earlier(now.AddHours(OwnerSessionDefaults.IdleHours), endsAtLatestUtc),
            AbsoluteExpiresUtc = Earlier(now.AddDays(OwnerSessionDefaults.AbsoluteDays), endsAtLatestUtc),
            DevicePlatform = device.Platform,
            DeviceBrowser = device.Browser,
            CreatedIp = device.Ip,
        };

        return await sessions.AddDerivedAsync(session, verifiedCredentialVersion, OwnerSessionDefaults.MaxActive, cancellationToken)
            ? new OpenedOwnerSession(session.Id, token.PlainToken)
            : null;
    }

    private static DateTime Earlier(DateTime first, DateTime second) => first < second ? first : second;
}
