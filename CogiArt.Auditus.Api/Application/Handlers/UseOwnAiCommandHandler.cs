// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>Removes the choice with its key; the own providers were never touched and are used again.</summary>
/// <param name="selections">The stored choice</param>
/// <param name="events">Writes the sign-in log row of a new endpoint</param>
public sealed class UseOwnAiCommandHandler(ISharedAiSelectionRepository selections, SignInEventRecorder events)
    : IRequestHandler<UseOwnAiCommand, bool>
{
    public async Task<bool> Handle(UseOwnAiCommand request, CancellationToken cancellationToken)
    {
        if (!await selections.RemoveAsync(cancellationToken))
        {
            return false;
        }

        await events.RecordAsync(
            SignInEventKind.LlmProviderEndpointChanged, SignInEventOutcome.Succeeded, null, request.Device, request.SessionId);
        return true;
    }
}
