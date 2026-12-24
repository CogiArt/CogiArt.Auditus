// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Mcp;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Application.Services;
using Microsoft.Extensions.Options;

namespace CogiArt.Auditus.Api.Presentation.Mcp;

/// <summary>
/// Auditus' gate in front of the library's MCP route, placed after the request guard and before the UI files and the sign-in. It acts
/// on every path routing could still send to that route (<see cref="McpRoutes.IsMcpPath"/>) and answers with an empty body: a foreign
/// <c>Origin</c> is 403; MCP in the internet mode (until its OAuth sign-in exists), forbidden by the configuration or switched off is
/// 404 for every method and every token. The one exception in the internet mode: with <see cref="McpSameMachineAccess"/> on, a request
/// that <see cref="McpSameMachineRule"/> admits (a program on the same server) passes this first rule; every other one stays 404. In front
/// of this gate the library's server mode already answers 404 to every caller that did not come over the proxy socket with a loopback
/// address (<c>Mcp.ServerAccess</c>); this rule is the second check. Everything else (methods, media type, body size, sign-in, brakes, limits) is the library's.
/// Every response of such a request carries <c>Cache-Control: no-store</c>. The switch is read from the database on every request, so
/// turning it off takes effect at once.
/// </summary>
/// <param name="next">The next step of the request pipeline</param>
/// <param name="options">The section <c>Auditus:Mcp</c> (hard switch and allowed origins)</param>
/// <param name="deployment">The section <c>Auditus:Deployment</c>; the internet mode switches MCP off for every other computer</param>
public sealed class McpGateMiddleware(RequestDelegate next, IOptions<McpOptions> options, IOptions<DeploymentOptions> deployment)
{
    public async Task InvokeAsync(HttpContext context, IMcpSettingsReader settings, McpSameMachineAccess sameMachine)
    {
        if (!McpRoutes.IsMcpPath(context.Request.Path))
        {
            await next(context);
            return;
        }

        context.Response.OnStarting(() =>
        {
            context.Response.Headers.CacheControl = McpRoutes.NoStore;
            return Task.CompletedTask;
        });

        if (McpOriginRule.IsRefused(context.Request, options.Value.AllowedOrigins))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        if ((deployment.Value.IsInternet && !IsFromSameMachine(context, sameMachine)) || !options.Value.Allowed || !await settings.IsEnabledAsync(context.RequestAborted))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        await next(context);
    }

    private static bool IsFromSameMachine(HttpContext context, McpSameMachineAccess sameMachine) =>
        sameMachine.IsOn && McpSameMachineRule.Admits(context.Connection.RemoteIpAddress);
}
