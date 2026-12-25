// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CogiArt.Auditus.Api.Presentation.Security;

/// <summary>
/// A route a session on the recovery way may use but the session of an emergency link may not: one that creates or changes access or
/// keys, or sends something to an address chosen in the request. It answers like any route closed to a restricted session, before the
/// input is bound and validated.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class RefusedToEmergencyLinkAttribute : Attribute, IAuthorizationFilter
{
    public void OnAuthorization(AuthorizationFilterContext context)
    {
        if (OwnerSessionFeature.Of(context.HttpContext) is not { AuthMethod: OwnerAuthMethod.EmergencyLink })
        {
            return;
        }

        context.HttpContext.Response.Headers[UnrestrictedSessionRequirement.ResponseHeaderName] =
            UnrestrictedSessionRequirement.ResponseHeaderValue;
        context.Result = new StatusCodeResult(StatusCodes.Status403Forbidden);
    }
}
