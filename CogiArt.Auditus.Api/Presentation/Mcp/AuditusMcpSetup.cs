// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Mcp;
using CogiArt.Common.Api.Mcp.Endpoints;
using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Common.Api.Mcp.Tools;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Mcp;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Presentation.Hosting;
using CogiArt.Auditus.Api.Presentation.Security;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace CogiArt.Auditus.Api.Presentation.Mcp;

/// <summary>
/// Auditus' use of the MCP area of CogiArt.Common, which brings the access tokens (create, list, revoke, retention), their sign-in on
/// <c>/mcp</c> with its Origin rule and failure brake, the call limits, the tool dispatcher with its untrusted frame and result cap, and
/// the token card. Auditus adds the options (its token prefix, server name and version, instructions, the frame notice of the chat, the
/// scopes masked (default) and unmasked, the second only with an explicit confirmation, the result limit of the chat, and the origins of
/// <c>Auditus:Mcp:AllowedOrigins</c>; in the internet mode the token prefix is the server's own, so a token made in the local mode and
/// carried to a server with the data folder is refused there), its tools (one per read skill, <see cref="AuditusMcpToolSource"/>), the knowledge resources, the
/// one app root may issue a token for on a server (Ratio, masked, <see cref="AuditusAppTokenCommandLine"/>), the
/// call log with its count per token in the list (<see cref="AuditusMcpCallCounter"/>), the pseudonym maps and the per-token call gate.
/// The owner routes keep Auditus' session rules by kind (<see cref="KcEndpointKindPolicies"/>) and create no token in the internet mode
/// (409 <c>NotAvailableInInternetMode</c>) unless MCP for programs on the same server is on (<see cref="McpSameMachineAccess"/>). The main switch and the installation's hard switch stay Auditus'
/// (<see cref="McpGateMiddleware"/>). In the library's server mode its <see cref="McpServerAccess"/> answers 404 to every other caller of
/// <c>/mcp</c> before the sign-in: <c>ThisMachine</c> with <see cref="McpSameMachineAccess"/> on, otherwise <c>Closed</c> (the local mode
/// does not read it).
/// </summary>
public static class AuditusMcpSetup
{
    /// <param name="mcp">The MCP options of CogiArt.Common, inside the AddCogiArtCommon callback</param>
    public static void Apply(KcMcpOptions mcp)
    {
        mcp.Enabled = true;
        mcp.TokenPrefix = McpDefaults.TokenPrefix;
        mcp.Route = McpRoutes.Pattern;
        mcp.ServerName = McpDefaults.ServerName;
        mcp.ServerVersion = ProductVersion.Current;
        mcp.ServerInstructions = McpServerTexts.Instructions;
        mcp.UntrustedContentNotice = ToolResultMarkers.UntrustedContentNotice;
        mcp.Scopes = McpScopes.All;
        mcp.DefaultScope = McpScopes.Masked;
        mcp.ConfirmScopes = McpScopes.NeedConfirmation;
        // A command of the server composes the library without AddAuditusMcpServer, which decides this for the service.
        mcp.ServerAccess = McpServerAccess.Closed;
        mcp.AppPartners = [new KcMcpAppPartner(McpDefaults.RatioApp, McpDefaults.RatioLabel, McpScopes.Masked)];
        mcp.Limits.MaxResultChars = AssistantDefaults.MaxToolResultChars;
    }

    public static IServiceCollection AddAuditusMcpServer(this IServiceCollection services)
    {
        services.AddOptions<CogiArtCommonOptions>().Configure<IOptions<McpOptions>, IOptions<DeploymentOptions>, McpSameMachineAccess>(
            (options, mcpOptions, deployment, sameMachine) =>
        {
            options.Mcp.ServerAccess = sameMachine.IsOn ? McpServerAccess.ThisMachine : McpServerAccess.Closed;
            options.Mcp.TokenPrefix = deployment.Value.IsInternet ? McpDefaults.ServerTokenPrefix : McpDefaults.TokenPrefix;
            var origins = mcpOptions.Value.AllowedOrigins;
            options.Mcp.OriginMode = origins.Length > 0 ? McpOriginMode.AllowList : McpOriginMode.RefuseAny;
            options.Mcp.AllowedOrigins = origins;
        });
        services.AddMcpServer()
            .WithMessageFilters(filters => filters.AddIncomingFilter(McpMessageAudit.Wrap))
            .WithRequestFilters(filters =>
            {
                filters.AddListToolsFilter(McpRequestAudit.ListTools);
                filters.AddCallToolFilter(McpRequestAudit.CallTool);
            })
            .WithListResourcesHandler((request, cancellationToken) =>
                Resources(request.Services).ListResourcesAsync(request, cancellationToken))
            .WithReadResourceHandler((request, cancellationToken) =>
                Resources(request.Services).ReadResourceAsync(request, cancellationToken));
        services.TryAddSingleton(McpCallLimits.Default);
        services.AddSingleton<McpTokenCallGate>();
        services.AddSingleton(provider =>
        {
            var mcp = provider.GetRequiredService<IOptions<McpOptions>>().Value;
            return new McpSameMachineAccess(
                mcp.Allowed && mcp.AllowFromSameMachine && provider.GetRequiredService<DeploymentProxyTrust>().TrustsUnixSocket);
        });
        services.AddSingleton<McpPseudonymMapStore>();
        services.AddScoped<McpSessionFactory>();
        services.AddScoped<McpReadableNames>();
        services.AddScoped<McpKnowledgeResources>();
        services.AddScoped<McpSkillCallHandler>();
        services.AddScoped<McpCallRecorder>();
        services.AddScoped<McpCurrentCall>();
        services.AddScoped<McpResourceHandlers>();
        services.AddScoped<IMcpTokenCallCounter, AuditusMcpCallCounter>();
        services.AddCogiArtCommonMcpToolSource<AuditusMcpToolSource>();
        return services;
    }

    public static IEndpointRouteBuilder MapAuditusMcp(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapCogiArtCommonMcp(CookieAuthenticationDefaults.AuthenticationScheme, Configure);

    private static void Configure(RouteHandlerBuilder endpoint, KcEndpointKind kind)
    {
        KcEndpointKindPolicies.Apply(endpoint, kind);
        if (kind == KcEndpointKind.SecretWrite)
        {
            endpoint.AddEndpointFilter(async (context, next) =>
            {
                var services = context.HttpContext.RequestServices;
                return services.GetRequiredService<IOptions<DeploymentOptions>>().Value.IsInternet
                    && !services.GetRequiredService<McpSameMachineAccess>().IsOn
                        ? Results.Conflict(new McpRefusal(nameof(McpTokenRefusal.NotAvailableInInternetMode)))
                        : await next(context);
            });
            endpoint.AddEndpointFilter<McpTokenSessionRecheckFilter>();
        }
    }

    private static McpResourceHandlers Resources(IServiceProvider? services) =>
        (services ?? throw new InvalidOperationException(McpServerTexts.InternalError)).GetRequiredService<McpResourceHandlers>();
}
