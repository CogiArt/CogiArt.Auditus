// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Queries;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Reads the effective settings and the tokens used today.
/// </summary>
/// <param name="settings">Effective note language and budget</param>
/// <param name="usage">Token counter of the day</param>
/// <param name="clock">Names today</param>
public sealed class GetAuditusSettingsQueryHandler(IAuditusSettingsProvider settings, ILlmUsageRepository usage, IAuditusClock clock)
    : IRequestHandler<GetAuditusSettingsQuery, AuditusSettingsSummary>
{
    public async Task<AuditusSettingsSummary> Handle(GetAuditusSettingsQuery request, CancellationToken cancellationToken)
    {
        var effective = await settings.GetAsync(cancellationToken);
        var used = await usage.GetTotalTokensAsync(clock.Today, cancellationToken);
        return new AuditusSettingsSummary(effective.NoteLanguage, effective.DailyTokenBudget, used, effective.StartGreeting);
    }
}
