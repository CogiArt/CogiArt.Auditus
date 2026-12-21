// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Queries;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Lists the stored providers. The key is never returned, only whether one is stored.
/// </summary>
/// <param name="repository">Reads the providers</param>
public sealed class ListLlmProvidersQueryHandler(ILlmSettingsRepository repository)
    : IRequestHandler<ListLlmProvidersQuery, List<LlmProviderSummary>>
{
    public async Task<List<LlmProviderSummary>> Handle(ListLlmProvidersQuery request, CancellationToken cancellationToken)
    {
        var providers = await repository.ListProvidersAsync(cancellationToken);
        return providers
            .Select(provider => new LlmProviderSummary(
                provider.ProviderId, provider.ProviderName, provider.BaseUrl, provider.RequiresApiKey,
                !string.IsNullOrEmpty(provider.ProtectedApiKey), provider.IsEnabled, provider.ApiVersion, provider.Priority))
            .ToList();
    }
}
