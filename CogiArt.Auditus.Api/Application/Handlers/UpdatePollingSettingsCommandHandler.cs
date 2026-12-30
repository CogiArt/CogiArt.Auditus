// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Assistant.Actions;
using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Stores the polling columns of the settings row; the timer reads them at its next check. A changed value goes into the action log.
/// </summary>
/// <param name="repository">Stores the single settings row</param>
/// <param name="time">Names the time of the change (UTC system time, never the installation clock, so a bad time zone cannot fail the save)</param>
/// <param name="schedule">The values as they are before the save</param>
/// <param name="changes">Writes the entry of a changed value</param>
/// <param name="transactions">Holds the save and its entries together</param>
public sealed class UpdatePollingSettingsCommandHandler(
    IAuditusSettingsRepository repository,
    TimeProvider time,
    IPollingScheduleProvider schedule,
    SettingsChangeLog changes,
    IAssistantActionTransactions transactions)
    : IRequestHandler<UpdatePollingSettingsCommand>
{
    public async Task<Unit> Handle(UpdatePollingSettingsCommand request, CancellationToken cancellationToken)
    {
        var input = request.Input;
        await using var transaction = await transactions.BeginAsync(cancellationToken);
        var before = await schedule.GetAsync(cancellationToken);
        await repository.SavePollingAsync(input.AutoPollingEnabled!.Value, input.PollIntervalMinutes!.Value, time.GetUtcNow().UtcDateTime, cancellationToken);
        await changes.RecordAsync(
            AssistantActionKind.AutomaticReading, AssistantActionValueRules.Flag(before.AutoPollingEnabled),
            AssistantActionValueRules.Flag(input.AutoPollingEnabled.Value), cancellationToken);
        await changes.RecordAsync(
            AssistantActionKind.ReadingInterval, AssistantActionValueRules.Interval(before.PollIntervalMinutes),
            AssistantActionValueRules.Interval(input.PollIntervalMinutes.Value), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Unit.Value;
    }
}
