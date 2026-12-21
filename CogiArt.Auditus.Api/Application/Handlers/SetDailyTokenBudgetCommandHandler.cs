// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Options;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Changes only the daily token budget of the settings row; the note language is left as stored (or unstored). A budget outside the
/// allowed range is refused with an exception, nothing is written then.
/// </summary>
/// <param name="repository">Reads and writes the single settings row</param>
/// <param name="options">The configured fallback values, for the effective budget before the change</param>
/// <param name="clock">Names the time of the change</param>
public sealed class SetDailyTokenBudgetCommandHandler(
    IAuditusSettingsRepository repository, IOptions<AuditusOptions> options, IAuditusClock clock)
    : IRequestHandler<SetDailyTokenBudgetCommand, int>
{
    public async Task<int> Handle(SetDailyTokenBudgetCommand request, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(request.DailyTokenBudget, AuditusSettingLimits.MinDailyTokenBudget);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(request.DailyTokenBudget, AuditusSettingLimits.MaxDailyTokenBudget);
        var before = EffectiveAuditusSettingsRule.Resolve(await repository.FindAsync(cancellationToken), options.Value).DailyTokenBudget;
        await repository.SaveDailyTokenBudgetAsync(request.DailyTokenBudget, clock.UtcNow, cancellationToken);
        return before;
    }
}
