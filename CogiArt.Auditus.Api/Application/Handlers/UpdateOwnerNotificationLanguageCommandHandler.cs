// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Stores the language of the notification messages when it is one of <see cref="OwnerNotificationLanguages.All"/>; the switch, the
/// bot, the chat and the link address stay untouched. Without a settings row the row is created with the defaults and this language.
/// </summary>
/// <param name="settings">Stores the language</param>
public sealed class UpdateOwnerNotificationLanguageCommandHandler(IOwnerNotificationSettingsRepository settings)
    : IRequestHandler<UpdateOwnerNotificationLanguageCommand, bool>
{
    public async Task<bool> Handle(UpdateOwnerNotificationLanguageCommand request, CancellationToken cancellationToken)
    {
        var language = request.Input.Language;
        if (!OwnerNotificationLanguages.IsAllowed(language))
        {
            return false;
        }

        await settings.SaveLanguageAsync(language!, cancellationToken);
        return true;
    }
}
