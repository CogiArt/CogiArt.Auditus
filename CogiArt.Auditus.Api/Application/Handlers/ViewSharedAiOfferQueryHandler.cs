// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Queries;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>Shows the offer of the other app without its keys and stores nothing.</summary>
/// <param name="house">Reads the other app</param>
public sealed class ViewSharedAiOfferQueryHandler(IHouseAiReader house) : IRequestHandler<ViewSharedAiOfferQuery, SharedAiOffer>
{
    public async Task<SharedAiOffer> Handle(ViewSharedAiOfferQuery request, CancellationToken cancellationToken)
    {
        var read = await house.ReadAsync(cancellationToken);
        var providers = read.Providers.Select(provider => new SharedAiOfferProvider(
            provider.ProviderId, provider.ProviderName, provider.BaseUrl,
            ProviderBaseUrlRule.Normalize(provider.BaseUrl, provider.RequiresApiKey, !string.IsNullOrEmpty(provider.ApiKey)) is not null,
            provider.Models.Select(model => new SharedAiOfferModel(model.ModelId, model.ModelName, model.ApiModelId)).ToList()));
        return new SharedAiOffer(read.Outcome, providers.ToList(), read.OnlyAtSource);
    }
}
