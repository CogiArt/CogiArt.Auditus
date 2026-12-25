// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Presentation.Security;

/// <summary>
/// Refuses the session of an emergency link on a route the library closes to it. The library's own gate reads its own sessions and does
/// nothing here, and some of those routes are open to a session on the recovery way.
/// </summary>
public static class EmergencyLinkRouteFilter
{
    public static async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        if (OwnerSessionFeature.Of(http) is { AuthMethod: OwnerAuthMethod.EmergencyLink } && http.GetEndpoint() is { } endpoint
            && KcEndpointKindPolicies.ClosedToEmergencyLink(endpoint))
        {
            http.Response.Headers[UnrestrictedSessionRequirement.ResponseHeaderName] = UnrestrictedSessionRequirement.ResponseHeaderValue;
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        return await next(context);
    }
}
