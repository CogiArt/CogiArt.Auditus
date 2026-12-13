// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Stores the owner's colour theme when it is one of <see cref="UiThemes.All"/>; the language stays untouched. The owner is the one owner
/// of the installation (<see cref="SingleRowIds.OwnerAccount"/>); with several members the id must come from the session instead.
/// </summary>
/// <param name="preferences">Stores the theme</param>
/// <param name="clock">Names the time of the change</param>
public sealed class UpdateOwnerThemeCommandHandler(IOwnerPreferenceRepository preferences, IDistillClock clock)
    : IRequestHandler<UpdateOwnerThemeCommand, bool>
{
    public async Task<bool> Handle(UpdateOwnerThemeCommand request, CancellationToken cancellationToken)
    {
        var theme = request.Input.Theme;
        if (!UiThemes.IsAllowed(theme))
        {
            return false;
        }

        await preferences.SaveThemeAsync(SingleRowIds.OwnerAccount, theme!, clock.UtcNow, cancellationToken);
        return true;
    }
}
