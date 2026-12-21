// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Auditus.Api.Presentation.Constants;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace CogiArt.Auditus.Api.Presentation.Hosting;

/// <summary>
/// The anonymous health route <see cref="HealthEndpoint.Path"/> (GET and HEAD) for the Windows installer and the updater: 200 with the
/// body <c>Healthy</c> when the database answers within <see cref="HealthEndpoint.DatabaseTimeoutSeconds"/> seconds (the answer is
/// reused for <see cref="DatabaseHealthCache.FreshForSeconds"/> seconds), otherwise 503
/// with <c>Unhealthy</c>; never cached, never more than that word. It needs no session and no request header, sits behind the host
/// filtering, the canonical local address (<c>localhost</c> is forwarded with 308, so a caller asks <c>127.0.0.1</c>) and the security
/// headers like every route; a write to the path is not mapped.
/// </summary>
public static class HealthEndpointSetup
{
    private static readonly string[] Methods = [HttpMethods.Get, HttpMethods.Head];

    public static IServiceCollection AddAuditusHealth(this IServiceCollection services)
    {
        services.AddSingleton<DatabaseHealthCache>();
        services.AddHealthChecks().AddCheck<DatabaseHealthCheck>(
            HealthEndpoint.DatabaseCheckName, timeout: TimeSpan.FromSeconds(HealthEndpoint.DatabaseTimeoutSeconds));
        return services;
    }

    public static IEndpointConventionBuilder MapAuditusHealth(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapHealthChecks(HealthEndpoint.Path)
            .WithMetadata(new HttpMethodMetadata(Methods))
            .AllowAnonymous();
}
