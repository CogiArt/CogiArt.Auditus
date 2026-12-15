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
