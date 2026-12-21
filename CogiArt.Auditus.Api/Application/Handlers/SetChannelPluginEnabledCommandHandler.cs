// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Queries;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Logging;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Switches an installed channel plugin on or off (always possible, also with accounts; an account of a switched-off plugin reads
/// nothing and shows <c>PluginMissing</c>). A stored change writes a row of the sign-in log, which alerts the owner.
/// </summary>
/// <param name="plugins">The installed plugins</param>
/// <param name="events">Writes the sign-in log</param>
/// <param name="clock">Change time</param>
public sealed class SetChannelPluginEnabledCommandHandler(IChannelPluginRepository plugins, SignInEventRecorder events, IAuditusClock clock)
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
