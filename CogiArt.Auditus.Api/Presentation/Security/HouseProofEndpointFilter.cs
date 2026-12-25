// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Presentation.Security;

/// <summary>The proof step (<see cref="AuditusHouseProofGate"/>) of an endpoint of the library.</summary>
public static class HouseProofEndpointFilter
{
    public static async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        var gate = http.RequestServices.GetRequiredService<AuditusHouseProofGate>();
        return await gate.RefusalAsync(http) is { } status ? Results.StatusCode(status) : await next(context);
    }
}
