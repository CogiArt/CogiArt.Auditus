// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Voice;
using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Switches spoken replies on or off and changes nothing else, through the speech area of the CogiArt.Common library
/// (<see cref="SpeechVoiceSettingsService.SetSpokenRepliesAsync"/>). Gives the switch before the change.
/// </summary>
/// <param name="voices">Writes the switch of the single speech settings row</param>
public sealed class SetSpokenRepliesCommandHandler(SpeechVoiceSettingsService voices) : IRequestHandler<SetSpokenRepliesCommand, bool>
{
    public Task<bool> Handle(SetSpokenRepliesCommand request, CancellationToken cancellationToken) =>
        voices.SetSpokenRepliesAsync(request.SpokenReplies, cancellationToken);
}
