// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Claims;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Presentation.Constants;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace CogiArt.Auditus.Api.Presentation.Security;

/// <summary>
/// Cookie events of the owner session: a missing or refused session is answered with a status code (401, 403) instead of a redirect,
/// and every cookie is checked against the server-side session row on every request (<see cref="OwnerSessionValidator"/>), so a
/// revoked, idle or too old session, a removed owner or a cookie of the time before server-side sessions (no session id claim) ends at
/// once and its cookie is deleted. Then the library is asked, for own sessions too, whether the sign-in at the other app still holds
/// (<see cref="SignInSessionKeeper"/>). A valid session is put on the request as <see cref="OwnerSessionFeature"/>.
/// Resolved per request (<c>EventsType</c>), so the scoped validator can be injected.
/// </summary>
/// <param name="validator">Checks the session id against the session rows</param>
/// <param name="keeper">Ends a session whose sign-in at the other app ended</param>
public sealed class OwnerCookieEvents(OwnerSessionValidator validator, SignInSessionKeeper keeper) : CookieAuthenticationEvents
{
    public override Task RedirectToLogin(RedirectContext<CookieAuthenticationOptions> context)
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    }

    public override Task RedirectToAccessDenied(RedirectContext<CookieAuthenticationOptions> context)
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    }

    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        var sessionToken = context.Principal?.FindFirstValue(SessionCookie.SessionIdClaimType);
        var session = await validator.ValidateAsync(sessionToken, context.HttpContext.RequestAborted);
        if (session is not null
            && await keeper.HoldsAsync(
                context.HttpContext, session.Id, session.AuthMethod == OwnerAuthMethod.House, context.HttpContext.RequestAborted))
        {
            context.HttpContext.Features.Set(new OwnerSessionFeature(session));
            return;
        }

        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    }
}
