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
/// Removes an installed channel plugin; refused with the account count while accounts use it. A removal writes a row of the sign-in
/// log, which alerts the owner.
/// </summary>
/// <param name="plugins">The installed plugins</param>
/// <param name="events">Writes the sign-in log</param>
public sealed class DeleteChannelPluginCommandHandler(IChannelPluginRepository plugins, SignInEventRecorder events)
    : IRequestHandler<DeleteChannelPluginCommand, ChannelPluginRemoval>
{
    public async Task<ChannelPluginRemoval> Handle(DeleteChannelPluginCommand request, CancellationToken cancellationToken)
    {
        var removal = await plugins.RemoveAsync(request.PluginId, cancellationToken);
        if (removal.Result == ChannelPluginRemoveResult.Removed)
        {
            await events.RecordAsync(
                SignInEventKind.ChannelPluginsChanged, SignInEventOutcome.Succeeded, null, request.Device, request.SessionId);
        }

        return removal;
    }
}
