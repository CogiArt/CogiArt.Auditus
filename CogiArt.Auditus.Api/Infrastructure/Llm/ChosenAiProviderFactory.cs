// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Services.Assistant.Providers.Generic;
using CogiArt.Common.Api.AppLink.SignIn;

namespace CogiArt.Auditus.Api.Infrastructure.Llm;

/// <summary>
/// Answers with the model the owner chose: the own default model while no model of the other app is chosen, else exactly that model.
/// While it is paused, locked out by the IT or its link is gone, there is no model: the own providers are never used in its place.
/// </summary>
/// <param name="own">Builds the own default model</param>
/// <param name="state">The choice and why it is not used now</param>
/// <param name="check">Checks a choice whose last successful check is some minutes old</param>
/// <param name="httpClientFactory">Supplies the HTTP client the provider talks through</param>
/// <param name="clock">Ages the last check</param>
/// <param name="retry">Keeps a failed check from being made again at once</param>
/// <param name="logger">Logs a failed check</param>
public sealed class ChosenAiProviderFactory(
    LlmProviderFactory own, SharedAiState state, SharedAiCheck check, IHttpClientFactory httpClientFactory, TimeProvider clock,
    SharedAiRetryHold retry, ILogger<ChosenAiProviderFactory> logger) : ILlmProviderFactory
{
    public async Task<ConfiguredLlm?> ResolveDefaultAsync(CancellationToken cancellationToken)
    {
        var read = await state.ReadAsync(cancellationToken);
        if (read is null)
        {
            return await own.ResolveDefaultAsync(cancellationToken);
        }

        if (IsDue(read.Value.Choice) && !retry.IsHeld(read.Value.Choice.Stamp, Now))
        {
            var asked = read.Value.Choice.Stamp;
            await CheckAsync(cancellationToken);
            read = await state.ReadAsync(cancellationToken);
            if (read is { Choice: var after } && after.Stamp == asked)
            {
                retry.Hold(asked, Now);
            }
        }

        if (read is not var (choice, pause) || pause != SharedAiPause.None)
        {
            return null;
        }

        var stored = new LlmProviderSetting
        {
            ProviderId = choice.ProviderId,
            ProviderName = choice.ProviderName,
            ProtectedApiKey = choice.ProtectedApiKey,
            BaseUrl = choice.BaseUrl,
            ApiVersion = choice.ApiVersion,
            RequiresApiKey = choice.RequiresApiKey,
            IsEnabled = true,
        };
        if (!LlmProviderReadiness.IsUsable(stored))
        {
            return null;
        }

        var provider = own.CreateProvider(stored, httpClientFactory.CreateClient(LlmProviderFactory.HttpClientName));
        return provider is null
            ? null
            : new ConfiguredLlm(provider, choice.ApiModelId, provider is GenericOpenAICompatibleProvider ? stored.BaseUrl : null);
    }

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    private bool IsDue(SharedAiSelection choice) =>
        choice.Pause == SharedAiPause.None
        && !SignInLimits.IsWithin(choice.ConfirmedUtc, Now, TimeSpan.FromMinutes(SharedAiLimits.RecheckAfterMinutes));

    private async Task CheckAsync(CancellationToken cancellationToken)
    {
        try
        {
            await check.RunAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("The check of the shared AI access failed ({ExceptionType})", exception.GetType().Name);
        }
    }
}

