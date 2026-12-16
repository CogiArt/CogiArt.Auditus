// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Which cloud recognition models can be used: those whose provider is stored, enabled and holds its key
/// (<see cref="LlmProviderReadiness"/>, and a key even when the provider is stored as one that needs none). Nothing is sent to find out.
/// </summary>
/// <param name="settings">The stored providers</param>
public sealed class CloudSpeechProviders(ILlmSettingsRepository settings)
{
    /// <summary>The ids of the usable choices, in the order of <see cref="CloudSpeechModels.All"/>.</summary>
    public async Task<IReadOnlyList<string>> ListUsableAsync(CancellationToken cancellationToken)
    {
        var providers = await settings.ListProvidersAsync(cancellationToken);
        return [.. CloudSpeechModels.All.Where(model => providers.Any(provider => Serves(provider, model))).Select(model => model.Id)];
    }

    /// <summary>The provider of a choice, or null when it cannot be used.</summary>
    /// <param name="model">The chosen model</param>
    public async Task<LlmProviderSetting?> FindUsableAsync(CloudSpeechModel model, CancellationToken cancellationToken)
    {
        var provider = await settings.ReadProviderAsync(model.ProviderId, cancellationToken);
        return provider is not null && Serves(provider, model) ? provider : null;
    }

    private static bool Serves(LlmProviderSetting provider, CloudSpeechModel model) =>
        string.Equals(provider.ProviderId, model.ProviderId, StringComparison.Ordinal)
        && !string.IsNullOrEmpty(provider.ProtectedApiKey)
        && LlmProviderReadiness.IsUsable(provider);
}
