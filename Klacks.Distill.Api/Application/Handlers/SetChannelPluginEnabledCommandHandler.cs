// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.ChannelPlugins;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Logging;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Switches an installed channel plugin on or off (always possible, also with accounts; an account of a switched-off plugin reads
/// nothing and shows <c>PluginMissing</c>). A stored change writes a row of the sign-in log, which alerts the owner.
/// </summary>
/// <param name="plugins">The installed plugins</param>
/// <param name="events">Writes the sign-in log</param>
/// <param name="clock">Change time</param>
public sealed class SetChannelPluginEnabledCommandHandler(IChannelPluginRepository plugins, SignInEventRecorder events, IDistillClock clock)
    : IRequestHandler<SetChannelPluginEnabledCommand, bool>
{
    public async Task<bool> Handle(SetChannelPluginEnabledCommand request, CancellationToken cancellationToken)
    {
        if (!await plugins.SetEnabledAsync(request.PluginId, request.Enabled, clock.UtcNow, cancellationToken))
        {
            return false;
        }

        await events.RecordAsync(
            SignInEventKind.ChannelPluginsChanged, SignInEventOutcome.Succeeded, null, request.Device, request.SessionId);
        return true;
    }
}
