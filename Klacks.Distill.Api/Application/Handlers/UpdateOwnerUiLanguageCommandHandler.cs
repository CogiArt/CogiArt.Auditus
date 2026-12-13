// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Stores the owner's UI language when it is one of <see cref="UiLanguages.All"/>, then makes the note language follow it in the one
/// conditional write of <see cref="IDistillSettingsRepository.FollowUiLanguageAsync"/>: only while the owner has not chosen a note
/// language himself (owner decision 2026-12-10). This is the one place where the UI language reaches the note language; the theme stays
/// untouched. The owner is the one owner of the installation (<see cref="SingleRowIds.OwnerAccount"/>); with several members the id
/// must come from the session instead.
/// </summary>
/// <param name="preferences">Stores the UI language</param>
/// <param name="settings">Lets the note language follow</param>
/// <param name="clock">Names the time of the change</param>
public sealed class UpdateOwnerUiLanguageCommandHandler(
    IOwnerPreferenceRepository preferences,
    IDistillSettingsRepository settings,
    IDistillClock clock) : IRequestHandler<UpdateOwnerUiLanguageCommand, bool>
{
    public async Task<bool> Handle(UpdateOwnerUiLanguageCommand request, CancellationToken cancellationToken)
    {
        var language = request.Input.Language;
        if (!UiLanguages.IsAllowed(language))
        {
            return false;
        }

        var now = clock.UtcNow;
        await preferences.SaveUiLanguageAsync(SingleRowIds.OwnerAccount, language!, now, cancellationToken);
        await settings.FollowUiLanguageAsync(language!, now, cancellationToken);
        return true;
    }
}
