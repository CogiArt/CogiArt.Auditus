// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CogiArt.Auditus.Api.Presentation.Security;

/// <summary>
/// A route a session on the recovery way may use but the session of an emergency link may not, such as one that sends a stored key to an
/// AI provider: answered like any route closed to a restricted session.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class RefusedToEmergencyLinkAttribute : ActionFilterAttribute
{
    public override void OnActionExecuting(ActionExecutingContext context)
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
