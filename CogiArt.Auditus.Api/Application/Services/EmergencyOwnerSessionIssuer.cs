// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>
/// Opens the session of an emergency link: restricted, never fresh, proved by no passkey and ending at the moment the link gives, however
/// much it is used.
/// </summary>
/// <param name="sessions">Stores the new session</param>
/// <param name="time">The time of the use</param>
public sealed class EmergencyOwnerSessionIssuer(IOwnerSessionRepository sessions, TimeProvider time)
{
    /// <param name="id">The row id of the new session</param>
    /// <param name="verifiedCredentialVersion">The credential version of the owner row the link was used against</param>
    /// <param name="endsUtc">The fixed end of the session</param>
    /// <param name="device">The device and address of the request</param>
    /// <returns>The row id and the session id for the cookie, or null when the end has passed or the credential version changed</returns>
    public async Task<OpenedOwnerSession?> OpenAsync(
        Guid id, long verifiedCredentialVersion, DateTime endsUtc, SignInDevice device, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        if (endsUtc <= now)
        {
            return null;
        }

        var token = OwnerSessionTokens.New();
        var session = new OwnerSession
        {
            Id = id,
            OwnerId = SingleRowIds.OwnerAccount,
            TokenHash = token.Hash,
            AuthMethod = OwnerAuthMethod.EmergencyLink,
            CreatedUtc = now,
            LastSeenUtc = now,
            AuthenticatedUtc = OwnerSession.NeverProvenUtc,
            RecoveryRestricted = true,
            IdleExpiresUtc = endsUtc,
            AbsoluteExpiresUtc = endsUtc,
            DevicePlatform = device.Platform,
            DeviceBrowser = device.Browser,
            CreatedIp = device.Ip,
        };

        return await sessions.AddEmergencyAsync(session, verifiedCredentialVersion, cancellationToken)
            ? new OpenedOwnerSession(session.Id, token.PlainToken)
            : null;
    }
}
