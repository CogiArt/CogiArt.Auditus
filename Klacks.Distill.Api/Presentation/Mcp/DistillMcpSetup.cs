// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Core;
using Klacks.Common.Api.Mcp;
using Klacks.Common.Api.Mcp.Endpoints;
using Klacks.Common.Api.Mcp.Tokens;
using Klacks.Common.Api.Mcp.Tools;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Mcp;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Presentation.Security;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Presentation.Mcp;

/// <summary>
/// Distill's use of the MCP area of Klacks.Common, which brings the access tokens (create, list, revoke, retention), their sign-in on
/// <c>/mcp</c> with its Origin rule and failure brake, the call limits, the tool dispatcher with its untrusted frame and result cap, and
/// the token card. Distill adds the options (its token prefix, server name and version, instructions, the frame notice of the chat, the
/// scopes masked (default) and unmasked, the second only with an explicit confirmation, the result limit of the chat, and the origins of
/// <c>Distill:Mcp:AllowedOrigins</c>), its tools (one per read skill, <see cref="DistillMcpToolSource"/>), the knowledge resources, the
/// call log with its count per token in the list (<see cref="DistillMcpCallCounter"/>), the pseudonym maps and the per-token call gate.
/// The owner routes keep Distill's session rules by kind (<see cref="KcEndpointKindPolicies"/>) and create no token in the internet mode
/// (409 <c>NotAvailableInInternetMode</c>). The main switch and the installation's hard switch stay Distill's
/// (<see cref="McpGateMiddleware"/>).
/// </summary>
public static class DistillMcpSetup
{
    /// <param name="mcp">The MCP options of Klacks.Common, inside the AddKlacksCommon callback</param>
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
        mcp.Limits.MaxResultChars = AssistantDefaults.MaxToolResultChars;
    }

    public static IServiceCollection AddDistillMcpServer(this IServiceCollection services)
    {
        services.AddOptions<KlacksCommonOptions>().Configure<IOptions<McpOptions>>((options, distill) =>
        {
            var origins = distill.Value.AllowedOrigins;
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
        services.AddSingleton<McpPseudonymMapStore>();
        services.AddScoped<McpSessionFactory>();
        services.AddScoped<McpKnowledgeResources>();
        services.AddScoped<McpSkillCallHandler>();
        services.AddScoped<McpCallRecorder>();
        services.AddScoped<McpCurrentCall>();
        services.AddScoped<McpResourceHandlers>();
        services.AddScoped<IMcpTokenCallCounter, DistillMcpCallCounter>();
        services.AddKlacksCommonMcpToolSource<DistillMcpToolSource>();
        return services;
    }

    public static IEndpointRouteBuilder MapDistillMcp(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapKlacksCommonMcp(CookieAuthenticationDefaults.AuthenticationScheme, Configure);

    private static void Configure(RouteHandlerBuilder endpoint, KcEndpointKind kind)
    {
        KcEndpointKindPolicies.Apply(endpoint, kind);
        if (kind == KcEndpointKind.SecretWrite)
        {
            endpoint.AddEndpointFilter(async (context, next) =>
                context.HttpContext.RequestServices.GetRequiredService<IOptions<DeploymentOptions>>().Value.IsInternet
                    ? Results.Conflict(new McpRefusal(nameof(McpTokenRefusal.NotAvailableInInternetMode)))
                    : await next(context));
        }
    }

    private static McpResourceHandlers Resources(IServiceProvider? services) =>
        (services ?? throw new InvalidOperationException(McpServerTexts.InternalError)).GetRequiredService<McpResourceHandlers>();
}
