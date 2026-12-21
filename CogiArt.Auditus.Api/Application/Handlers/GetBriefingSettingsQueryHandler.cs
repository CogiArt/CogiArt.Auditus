// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Queries;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Reads the effective briefing settings.
/// </summary>
/// <param name="settings">Merges the stored settings over the defaults</param>
public sealed class GetBriefingSettingsQueryHandler(IAuditusSettingsProvider settings) : IRequestHandler<GetBriefingSettingsQuery, BriefingSettingsSummary>
{
    public async Task<BriefingSettingsSummary> Handle(GetBriefingSettingsQuery request, CancellationToken cancellationToken)
    {
        var effective = await settings.GetAsync(cancellationToken);
        return new BriefingSettingsSummary(effective.BriefingSentence, effective.BriefingPauseHours);
    }
}
