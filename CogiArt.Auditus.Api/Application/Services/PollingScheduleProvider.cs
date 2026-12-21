// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Application.Resources;
using Microsoft.Extensions.Options;

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>
/// Merges the stored schedule over the configuration: the stored interval wins, else the configured one; both are kept inside the limits.
/// </summary>
/// <param name="repository">Reads the stored settings row</param>
/// <param name="options">Configured interval and the operator kill switch</param>
public sealed class PollingScheduleProvider(IAuditusSettingsRepository repository, IOptions<AuditusOptions> options) : IPollingScheduleProvider
{
    public async Task<EffectivePollingSchedule> GetAsync(CancellationToken cancellationToken)
    {
        var stored = await repository.FindAsync(cancellationToken);
        var interval = Math.Clamp(
            stored?.PollIntervalMinutes ?? options.Value.PollIntervalMinutes,
            AuditusSettingLimits.MinPollIntervalMinutes,
            AuditusSettingLimits.MaxPollIntervalMinutes);
        return new EffectivePollingSchedule(stored?.AutoPollingEnabled ?? true, interval, !options.Value.PollingEnabled);
    }
}
