// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Stores the polling columns of the settings row; the timer reads them at its next check.
/// </summary>
/// <param name="repository">Stores the single settings row</param>
/// <param name="time">Names the time of the change (UTC system time, never the installation clock, so a bad time zone cannot fail the save)</param>
public sealed class UpdatePollingSettingsCommandHandler(IAuditusSettingsRepository repository, TimeProvider time)
    : IRequestHandler<UpdatePollingSettingsCommand>
{
    public async Task<Unit> Handle(UpdatePollingSettingsCommand request, CancellationToken cancellationToken)
    {
        var input = request.Input;
        await repository.SavePollingAsync(input.AutoPollingEnabled!.Value, input.PollIntervalMinutes!.Value, time.GetUtcNow().UtcDateTime, cancellationToken);
        return Unit.Value;
    }
}
