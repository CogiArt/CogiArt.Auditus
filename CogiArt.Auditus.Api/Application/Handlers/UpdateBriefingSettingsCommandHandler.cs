// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Stores the briefing columns of the settings row only.
/// </summary>
/// <param name="repository">Stores the single settings row</param>
/// <param name="time">Names the time of the change (UTC system time, never the installation clock, so a bad time zone cannot fail the save)</param>
public sealed class UpdateBriefingSettingsCommandHandler(IAuditusSettingsRepository repository, TimeProvider time)
    : IRequestHandler<UpdateBriefingSettingsCommand>
{
    public async Task<Unit> Handle(UpdateBriefingSettingsCommand request, CancellationToken cancellationToken)
    {
        var input = request.Input;
        await repository.SaveBriefingAsync(input.SentenceEnabled!.Value, input.PauseHours!.Value, time.GetUtcNow().UtcDateTime, cancellationToken);
        return Unit.Value;
    }
}
