// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Common.Api.Auth;

namespace CogiArt.Auditus.Api.Presentation.Security;

/// <summary>
/// Refuses the session of an emergency link on a route the library closes to it. The library's own gate reads its own sessions and does
/// nothing here, and some of those routes are open to a session on the recovery way.
/// </summary>
public static class EmergencyLinkRouteFilter
{
    /// <param name="endpoint">An endpoint of the application</param>
    public static bool Closes(Endpoint endpoint) => KcRecoveryRestriction.ClosedToEmergencyLink([endpoint]).Count > 0;

    public static async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        if (OwnerSessionFeature.Of(http) is { AuthMethod: OwnerAuthMethod.EmergencyLink } && http.GetEndpoint() is { } endpoint
            && Closes(endpoint))
        {
            http.Response.Headers[UnrestrictedSessionRequirement.ResponseHeaderName] = UnrestrictedSessionRequirement.ResponseHeaderValue;
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        return await next(context);
    }
}
