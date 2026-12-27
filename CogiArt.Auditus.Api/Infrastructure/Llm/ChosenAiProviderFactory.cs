// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Services.Assistant.Providers.Generic;
using Microsoft.Extensions.Options;

namespace CogiArt.Auditus.Api.Infrastructure.Llm;

/// <summary>
/// Answers with the model the owner chose: the own default model while no model of the other app is chosen, else exactly that model.
/// While it is paused, locked out by the IT or its link is gone, there is no model: the own providers are never used in its place.
/// </summary>
/// <param name="own">Builds the own default model</param>
/// <param name="selections">The stored choice</param>
/// <param name="house">The link the choice belongs to</param>
/// <param name="httpClientFactory">Supplies the HTTP client the provider talks through</param>
/// <param name="administration">The IT lock</param>
public sealed class ChosenAiProviderFactory(
    LlmProviderFactory own, ISharedAiSelectionRepository selections, IHouseAiReader house, IHttpClientFactory httpClientFactory,
    IOptions<AdministrationOptions> administration) : ILlmProviderFactory
{
    public async Task<ConfiguredLlm?> ResolveDefaultAsync(CancellationToken cancellationToken)
    {
        var choice = await selections.FindAsync(cancellationToken);
        if (choice is null)
        {
            return await own.ResolveDefaultAsync(cancellationToken);
        }

        if (choice.Pause != SharedAiPause.None || administration.Value.ProviderSettingsLocked
            || await house.PairedLinkIdAsync(cancellationToken) != choice.LinkId)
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
}
