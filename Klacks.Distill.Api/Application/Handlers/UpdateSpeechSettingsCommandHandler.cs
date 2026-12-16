// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Changes the speech settings: the engine, the switch for spoken replies, the voice and the switches for the AI correction and the
/// local cleanup. The cleanup may be switched on while no cleanup service is configured; it then simply does nothing. The address of the speech service is not part
/// of them (it is configured), so choosing the local engine never fails. It is a partial update: only what the request names is
/// written (the engine always), so a request with the engine alone never turns the default of a switch or the voice into a stored
/// choice. A voice outside <see cref="SpeechVoiceIds.All"/> or a recognition model outside
/// <see cref="SpeechModelIds.RecognitionChoices"/>, or a cloud model whose provider has no key, is refused and nothing is stored then. A request that names a recognition model
/// also wakes the installation of the speech models. The time of the change is the UTC
/// system time, never the installation clock.
/// </summary>
/// <param name="repository">Stores the single settings row</param>
/// <param name="cloudProviders">Knows whether a cloud model can be used</param>
/// <param name="trigger">Wakes the installation of the speech models</param>
/// <param name="time">Names the time of the change</param>
public sealed class UpdateSpeechSettingsCommandHandler(
    ISpeechSettingsRepository repository, CloudSpeechProviders cloudProviders, SpeechModelInstallTrigger trigger, TimeProvider time)
    : IRequestHandler<UpdateSpeechSettingsCommand, UpdateSpeechSettingsResult>
{
    public async Task<UpdateSpeechSettingsResult> Handle(UpdateSpeechSettingsCommand request, CancellationToken cancellationToken)
    {
        var input = request.Input;
        if (input.ReplyVoice is not null && !SpeechVoiceIds.All.Contains(input.ReplyVoice, StringComparer.Ordinal))
        {
            return UpdateSpeechSettingsResult.ReplyVoiceNotAllowed;
        }

        if (input.RecognitionModel is not null && !await IsAllowedAsync(input.RecognitionModel, cancellationToken))
        {
            return UpdateSpeechSettingsResult.RecognitionModelNotAllowed;
        }

        await repository.SaveAsync(
            input.Engine!.Value, input.SpokenReplies, input.ReplyVoice, input.AiCorrection, input.Cleanup, input.RecognitionModel, time.GetUtcNow().UtcDateTime,
            cancellationToken);
        if (input.RecognitionModel is not null)
        {
            trigger.Request();
        }

        return UpdateSpeechSettingsResult.Updated;
    }

    private async Task<bool> IsAllowedAsync(string model, CancellationToken cancellationToken) =>
        CloudSpeechModels.Find(model) is { } cloudModel
            ? await cloudProviders.FindUsableAsync(cloudModel, cancellationToken) is not null
            : SpeechModelIds.RecognitionChoices.Contains(model, StringComparer.Ordinal);
}
