// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Mcp;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Options;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Stores the MCP main switch. Nothing is written in the internet mode without MCP for programs on the same server (MCP from outside
/// waits for its own sign-in) or when the installation's configuration forbids MCP.
/// </summary>
/// <param name="settings">Writes the switch</param>
/// <param name="options">The <c>Auditus:Mcp</c> configuration</param>
/// <param name="deployment">The <c>Auditus:Deployment</c> configuration</param>
/// <param name="time">Names the time of the change</param>
/// <param name="sameMachine">Whether MCP for programs on the same server is on</param>
public sealed class UpdateMcpSettingsCommandHandler(
    IMcpSettingsRepository settings, IOptions<McpOptions> options, IOptions<DeploymentOptions> deployment, TimeProvider time,
    McpSameMachineAccess sameMachine)
    : IRequestHandler<UpdateMcpSettingsCommand, UpdateMcpSettingsResult>
{
    public async Task<UpdateMcpSettingsResult> Handle(UpdateMcpSettingsCommand request, CancellationToken cancellationToken)
    {
        if (deployment.Value.IsInternet && !sameMachine.IsOn)
        {
            return UpdateMcpSettingsResult.NotAvailableInInternetMode;
        }

        if (!options.Value.Allowed)
        {
            return UpdateMcpSettingsResult.DisabledByConfiguration;
        }

        await settings.SetEnabledAsync(request.Input.Enabled, time.GetUtcNow().UtcDateTime, cancellationToken);
        return UpdateMcpSettingsResult.Updated;
    }
}
