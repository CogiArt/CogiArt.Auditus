// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Options;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Stores the settings row; the next pass reads it. The start greeting mode is written only when the request carries it. A restricted
/// session that asks for a higher budget than the effective one (stored row merged with the configuration) is refused and nothing is
/// stored, not even the language. A note language that differs from the effective one is the owner's own choice and is marked as such,
/// so the UI language no longer moves it; language and mark are one write. Sending the effective language back (as the budget card does)
/// writes and marks no language.
/// </summary>
/// <param name="repository">Stores the single settings row</param>
/// <param name="options">The configured fallback values, for the effective budget</param>
/// <param name="clock">Names the time of the change</param>
public sealed class UpdateAuditusSettingsCommandHandler(
    IAuditusSettingsRepository repository, IOptions<AuditusOptions> options, IAuditusClock clock)
    : IRequestHandler<UpdateAuditusSettingsCommand, UpdateAuditusSettingsResult>
{
    public async Task<UpdateAuditusSettingsResult> Handle(UpdateAuditusSettingsCommand request, CancellationToken cancellationToken)
    {
        var input = request.Input;
        var budget = input.DailyTokenBudget!.Value;
        var effective = EffectiveAuditusSettingsRule.Resolve(await repository.FindAsync(cancellationToken), options.Value);
        if (!DailyTokenBudgetRules.MayChange(request.RecoveryRestricted, effective.DailyTokenBudget, budget))
        {
            return UpdateAuditusSettingsResult.BudgetRaiseRefused;
        }

        if (!string.Equals(input.NoteLanguage, effective.NoteLanguage, StringComparison.OrdinalIgnoreCase))
        {
            await repository.SaveNoteLanguageAsync(input.NoteLanguage, clock.UtcNow, cancellationToken);
        }

        await repository.SaveDailyTokenBudgetAsync(budget, clock.UtcNow, cancellationToken);

        if (input.StartGreeting is { } startGreeting)
        {
            await repository.SaveStartGreetingAsync(startGreeting, clock.UtcNow, cancellationToken);
        }

        return UpdateAuditusSettingsResult.Saved;
    }
}
