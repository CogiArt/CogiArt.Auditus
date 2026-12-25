// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Common.Api.AppLink.SignIn;
using CogiArt.Common.Api.AppLink.SignIn.Linked;

namespace CogiArt.Auditus.Api.Presentation.Security;

/// <summary>
/// On the library's start route of the sign-in at the other app: before the sign-in was handed over no such session can open
/// (<see cref="OwnDoor.HandedOverRow"/>), so the start is refused here and the browser is not sent to the other app. Every other route
/// passes.
/// </summary>
public sealed class SignInStartAfterHandOverFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        if (http.GetEndpoint() is RouteEndpoint route
            && string.Equals(route.RoutePattern.RawText?.TrimStart('/'), SignInRoutes.Start, StringComparison.Ordinal)
            && await http.RequestServices.GetRequiredService<IOwnerAccountRepository>().FindAsync(http.RequestAborted) is var owner
            && (owner is null || !OwnDoor.IsHandedOver(owner)))
        {
            return Results.Json(new SignInRefusal(SignInStartReasons.NotLinked), statusCode: StatusCodes.Status409Conflict);
        }

        return await next(context);
    }
}
