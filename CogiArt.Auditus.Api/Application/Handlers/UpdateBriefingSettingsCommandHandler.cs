// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using CogiArt.Auditus.Api.Application.Assistant.Actions;
using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Options;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Stores the briefing columns of the settings row only. A changed value goes into the action log.
/// </summary>
/// <param name="repository">Stores the single settings row</param>
/// <param name="time">Names the time of the change (UTC system time, never the installation clock, so a bad time zone cannot fail the save)</param>
/// <param name="options">The configured values behind the values not stored yet</param>
/// <param name="changes">Writes the entry of a changed value</param>
/// <param name="transactions">Holds the save and its entries together</param>
public sealed class UpdateBriefingSettingsCommandHandler(
    IAuditusSettingsRepository repository,
    TimeProvider time,
    IOptions<AuditusOptions> options,
    SettingsChangeLog changes,
    IAssistantActionTransactions transactions)
    : IRequestHandler<UpdateBriefingSettingsCommand>
{
    public async Task<Unit> Handle(UpdateBriefingSettingsCommand request, CancellationToken cancellationToken)
    {
        var input = request.Input;
        await using var transaction = await transactions.BeginAsync(cancellationToken);
        var before = EffectiveAuditusSettingsRule.Resolve(await repository.FindAsync(cancellationToken), options.Value);
        await repository.SaveBriefingAsync(input.SentenceEnabled!.Value, input.PauseHours!.Value, time.GetUtcNow().UtcDateTime, cancellationToken);
        await changes.RecordAsync(
            AssistantActionKind.BriefingSentence, AssistantActionValueRules.Flag(before.BriefingSentence),
            AssistantActionValueRules.Flag(input.SentenceEnabled.Value), cancellationToken);
        await changes.RecordAsync(
            AssistantActionKind.BriefingPause, before.BriefingPauseHours.ToString(CultureInfo.InvariantCulture),
            input.PauseHours.Value.ToString(CultureInfo.InvariantCulture), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Unit.Value;
    }
}
