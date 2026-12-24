// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Mcp;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Application.Queries;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Options;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Reads the MCP main switch (off when nothing is stored) and whether the installation's configuration allows MCP at all. A switch that
/// is stored on while the configuration forbids MCP, or in the internet mode without MCP for programs on the same server, is reported as off.
/// </summary>
/// <param name="settings">Reads the switch</param>
/// <param name="options">The <c>Auditus:Mcp</c> configuration</param>
/// <param name="deployment">The <c>Auditus:Deployment</c> configuration</param>
/// <param name="sameMachine">Whether MCP for programs on the same server is on</param>
public sealed class GetMcpSettingsQueryHandler(IMcpSettingsReader settings, IOptions<McpOptions> options, IOptions<DeploymentOptions> deployment,
    McpSameMachineAccess sameMachine)
    : IRequestHandler<GetMcpSettingsQuery, McpSettingsSummary>
{
    public async Task<McpSettingsSummary> Handle(GetMcpSettingsQuery request, CancellationToken cancellationToken)
    {
        var allowed = options.Value.Allowed;
        var internet = deployment.Value.IsInternet;
        var enabled = allowed && (!internet || sameMachine.IsOn) && await settings.IsEnabledAsync(cancellationToken);
        return new McpSettingsSummary(enabled, allowed, internet, sameMachine.IsOn);
    }
}
