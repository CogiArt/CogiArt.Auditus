// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Application.Queries;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Options;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>Answers from stored state; the other app is not asked.</summary>
/// <param name="selections">The stored choice</param>
/// <param name="house">The link to the other app</param>
/// <param name="connectedApps">The apps connected to this one</param>
/// <param name="administration">The IT lock</param>
public sealed class GetSharedAiStatusQueryHandler(
    ISharedAiSelectionRepository selections, IHouseAiReader house, IConnectedAppsReader connectedApps,
    IOptions<AdministrationOptions> administration)
    : IRequestHandler<GetSharedAiStatusQuery, SharedAiStatus>
{
    public async Task<SharedAiStatus> Handle(GetSharedAiStatusQuery request, CancellationToken cancellationToken)
    {
        var linkId = await house.PairedLinkIdAsync(cancellationToken);
        var locked = administration.Value.ProviderSettingsLocked;
        var row = await selections.FindAsync(cancellationToken);
        var choice = row is null
            ? null
            : new SharedAiChoice(
                row.ProviderId, row.ProviderName, row.BaseUrl, row.ModelId, row.ModelName, row.ApiModelId,
                row.Pause != SharedAiPause.None ? row.Pause
                : locked ? SharedAiPause.Locked
                : linkId != row.LinkId ? SharedAiPause.NotPaired
                : SharedAiPause.None);
        return new SharedAiStatus(linkId is not null, locked, await connectedApps.AnyAsync(cancellationToken), choice);
    }
}
