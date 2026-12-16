// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// One pass of the automatic installation of the speech models: with speech switched off nothing is asked and the state is
/// <see cref="SpeechModelInstallState.NotNeeded"/>; otherwise the local speech service at the configured address is asked which
/// models it has, and the chosen recognition model and the voice are installed when missing, in that order, one after the other; a
/// recognition model that was not chosen is never loaded, and with a cloud model only the voice is. The state and the installed models in <see cref="SpeechModelInstallStatus"/>
/// follow each step. A model the service refuses does not stop the next one (a broken download of the recognition model must not
/// cost the voice), and Parakeet is installed in its place when another chosen model fails, so the speech input works; a service that does not answer ends the pass. After any failure the pass ends with
/// <see cref="SpeechModelInstallState.FailedWillRetry"/> (the caller waits and tries again). Only the model id and the kind of a
/// failure are logged, never the address or the key.
/// </summary>
/// <param name="repository">Reads the speech settings</param>
/// <param name="target">Supplies the address and the defaults</param>
/// <param name="client">Lists and installs the models of the speech service</param>
/// <param name="status">Receives the state of each step</param>
/// <param name="logger">Receives the start, the success and the failure of an installation</param>
public sealed class SpeechModelInstaller(
    ISpeechSettingsRepository repository,
    LocalSpeechTarget target,
    ILocalSpeechModelsClient client,
    SpeechModelInstallStatus status,
    ILogger<SpeechModelInstaller> logger)
{
    public async Task<SpeechModelInstallState> RunOnceAsync(CancellationToken cancellationToken)
    {
        var settings = target.Resolve(await repository.FindAsync(cancellationToken));
        if (settings.Engine != SpeechEngine.LocalStt)
        {
            return Report(SpeechModelInstallState.NotNeeded);
        }

        var installed = await client.ListInstalledAsync(target.Address, cancellationToken);
        if (installed is null)
        {
            logger.LogInformation("The local speech service did not list its models; Distill tries again later");
            return Report(SpeechModelInstallState.FailedWillRetry);
        }

        status.SetInstalled(installed);
        var present = new HashSet<string>(installed, StringComparer.Ordinal);
        var failed = false;
        var needed = new Queue<string>(
            SpeechModelIds.IsCloud(settings.RecognitionModel) ? [SpeechModelIds.Voice] : [settings.RecognitionModel, SpeechModelIds.Voice]);
        while (needed.TryDequeue(out var modelId))
        {
            if (present.Contains(modelId))
            {
                continue;
            }

            Report(SpeechModelInstallState.Installing);
            logger.LogInformation("Installing the speech model {ModelId}", modelId);
            var failure = await client.InstallAsync(target.Address, modelId, cancellationToken);
            if (failure is { } kind)
            {
                logger.LogWarning("The speech model {ModelId} could not be installed ({Kind}); Distill tries again later", modelId, kind);
                if (kind == SpeechFailureKind.Unreachable)
                {
                    return Report(SpeechModelInstallState.FailedWillRetry);
                }

                failed = true;
                if (modelId == SpeechModelIds.Ribbon)
                {
                    needed.Enqueue(SpeechModelIds.Recognition);
                }

                continue;
            }

            present.Add(modelId);
            status.SetInstalled(new HashSet<string>(present, StringComparer.Ordinal));

            logger.LogInformation("The speech model {ModelId} is installed", modelId);
        }

        return Report(failed ? SpeechModelInstallState.FailedWillRetry : SpeechModelInstallState.Ready);
    }

    private SpeechModelInstallState Report(SpeechModelInstallState state)
    {
        status.Set(state);
        return state;
    }
}
