// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Tells whether speech input can be used now. With the local engine (stored, or the default when nothing is stored) the health
/// route of the configured speech service is asked; with speech switched off the answer is
/// <see cref="SpeechFailureKind.NotConfigured"/> and nothing is asked. The engine of the answer is the one that applies. It also says
/// whether the chosen recognition model is installed. With a cloud model the answer says whether its provider is set up with a key;
/// the provider is not asked.
/// </summary>
/// <param name="repository">Reads the speech settings</param>
/// <param name="target">Supplies the address and the defaults</param>
/// <param name="client">Talks to the local speech service</param>
/// <param name="cloudProviders">Finds the provider of a chosen cloud model</param>
/// <param name="models">Knows which speech models are installed</param>
public sealed class GetSpeechStatusQueryHandler(
    ISpeechSettingsRepository repository,
    LocalSpeechTarget target,
    ILocalSttClient client,
    CloudSpeechProviders cloudProviders,
    SpeechModelInstallStatus models)
    : IRequestHandler<GetSpeechStatusQuery, SpeechStatus>
{
    public async Task<SpeechStatus> Handle(GetSpeechStatusQuery request, CancellationToken cancellationToken)
    {
        var settings = target.Resolve(await repository.FindAsync(cancellationToken));
        if (settings.Engine != SpeechEngine.LocalStt)
        {
            return new SpeechStatus(settings.Engine, false, SpeechFailureKind.NotConfigured, SpeechModelInstallState.NotNeeded);
        }

        if (CloudSpeechModels.Find(settings.RecognitionModel) is { } cloudModel)
        {
            var usable = await cloudProviders.FindUsableAsync(cloudModel, cancellationToken) is not null;
            return new SpeechStatus(
                settings.Engine, usable, usable ? null : SpeechFailureKind.CloudKeyMissing, SpeechModelInstallState.NotNeeded);
        }

        var reason = await client.CheckHealthAsync(target.Address, cancellationToken);
        return new SpeechStatus(settings.Engine, reason is null, reason, models.StateOf(settings.RecognitionModel));
    }
}
