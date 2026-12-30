// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Application.Queries;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Options;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>Answers from what Auditus holds; the other app is not asked.</summary>
/// <param name="state">The choice and why it is not used now</param>
/// <param name="house">The link to the other app</param>
/// <param name="connectedApps">The apps connected to this one</param>
/// <param name="administration">The IT lock</param>
/// <param name="voice">The voice of the shared settings</param>
public sealed class GetSharedAiStatusQueryHandler(
    SharedAiState state, IHouseAiReader house, IConnectedAppsReader connectedApps,
    IOptions<AdministrationOptions> administration, IHouseVoice voice)
    : IRequestHandler<GetSharedAiStatusQuery, SharedAiStatus>
{
    public async Task<SharedAiStatus> Handle(GetSharedAiStatusQuery request, CancellationToken cancellationToken)
    {
        var linkId = await house.PairedLinkIdAsync(cancellationToken);
        var locked = administration.Value.ProviderSettingsLocked;
        var choice = await state.ReadAsync(cancellationToken) is var (row, pause)
            ? new SharedAiChoice(
                row.ProviderId, row.ProviderName, row.BaseUrl, row.ModelId, row.ModelName, row.ApiModelId, pause)
            : null;
        return new SharedAiStatus(linkId is not null, locked, await connectedApps.AnyAsync(cancellationToken), choice,
            await voice.CurrentAsync(cancellationToken) is not null);
    }
}
