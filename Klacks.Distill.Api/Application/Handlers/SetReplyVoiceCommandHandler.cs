// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Speech.Settings;
using Klacks.Common.Api.Speech.Voice;
using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Changes the voice that reads the answers and nothing else, through the speech area of the Klacks.Common library
/// (<see cref="SpeechVoiceSettingsService.SetReplyVoiceAsync"/>): a voice outside <see cref="SpeechVoiceIds.All"/> is refused with an
/// exception and nothing is written. Gives the voice before the change.
/// </summary>
/// <param name="voices">Writes the voice of the single speech settings row</param>
public sealed class SetReplyVoiceCommandHandler(SpeechVoiceSettingsService voices) : IRequestHandler<SetReplyVoiceCommand, string>
{
    public Task<string> Handle(SetReplyVoiceCommand request, CancellationToken cancellationToken) =>
        voices.SetReplyVoiceAsync(request.ReplyVoice, cancellationToken);
}
