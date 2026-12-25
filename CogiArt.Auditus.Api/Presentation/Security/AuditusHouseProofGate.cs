// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.Auth.Sessions;
using OwnerAuthMethod = CogiArt.Auditus.Api.Domain.Enums.OwnerAuthMethod;
using OwnerSession = CogiArt.Auditus.Api.Domain.Models.OwnerSession;

namespace CogiArt.Auditus.Api.Presentation.Security;

/// <summary>
/// The one place that decides, directly before a step that sends something new out of the installation, whether a session that came from
/// a sign-in at another app may take it: not when it is restricted to the recovery way, only with a fresh proof, and only when the other
/// app, asked now, still holds the session. An own session passes and is never asked about, because the other app knows none of them and
/// would answer that it has ended. The routes that take this step carry <see cref="IHouseProofStep"/>.
/// </summary>
/// <param name="keeper">Asks the other app</param>
/// <param name="time">The moment the freshness is taken at</param>
public sealed class AuditusHouseProofGate(SignInSessionKeeper keeper, TimeProvider time)
{
    /// <summary>Sets the header of a refusal on the response.</summary>
    /// <param name="http">The request, its session already validated</param>
    /// <returns>The status of the refusal; null when the step may go on</returns>
    public async Task<int?> RefusalAsync(HttpContext http)
    {
        if (OwnerSessionFeature.Of(http) is not { AuthMethod: OwnerAuthMethod.House or OwnerAuthMethod.EmergencyLink } session)
        {
            return null;
        }

        if (session.RecoveryRestricted)
        {
            http.Response.Headers[UnrestrictedSessionRequirement.ResponseHeaderName] = UnrestrictedSessionRequirement.ResponseHeaderValue;
            return StatusCodes.Status403Forbidden;
        }

        if (!OwnerSession.IsFresh(session.AuthenticatedUtc, time.GetUtcNow().UtcDateTime))
        {
            return Refused(http, FreshSignInRequirement.ResponseHeaderValue);
        }

        return await keeper.AskNowAsync(session.Id, http.RequestAborted) switch
        {
            HouseSessionState.Holds => null,
            HouseSessionState.Ended => StatusCodes.Status401Unauthorized,
            _ => Refused(http, FreshSignInRequirement.HouseUnreachableHeaderValue),
        };
    }

    private static int Refused(HttpContext http, string value)
    {
        http.Response.Headers[FreshSignInRequirement.ResponseHeaderName] = value;
        return StatusCodes.Status403Forbidden;
    }
}
