// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Queries;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Reads the effective polling schedule.
/// </summary>
/// <param name="schedule">Merges the stored schedule over the configuration</param>
public sealed class GetPollingSettingsQueryHandler(IPollingScheduleProvider schedule)
    : IRequestHandler<GetPollingSettingsQuery, PollingSettingsSummary>
{
    public async Task<PollingSettingsSummary> Handle(GetPollingSettingsQuery request, CancellationToken cancellationToken)
    {
        var effective = await schedule.GetAsync(cancellationToken);
        return new PollingSettingsSummary(effective.AutoPollingEnabled, effective.PollIntervalMinutes, effective.DisabledByServer);
    }
}
