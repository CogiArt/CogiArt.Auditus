// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Auditus.Api.Application.Interfaces;

namespace CogiArt.Auditus.Api.Application.Preferences;

/// <summary>
/// Lets the note language follow a stored UI language (owner decision 2026-12-10): after the CogiArt.Common preferences area stored the
/// owner's UI language, the one conditional write of <see cref="IAuditusSettingsRepository.FollowUiLanguageAsync"/> changes the note
/// language only while the owner has not chosen one himself. The theme never reaches it. The time is the time the language was stored.
/// </summary>
/// <param name="settings">Lets the note language follow</param>
public sealed class NoteLanguageFollowsUiLanguage(IAuditusSettingsRepository settings) : IUiLanguageChangedHook
{
    public Task OnChangedAsync(string language, DateTime changedUtc, CancellationToken cancellationToken) =>
        settings.FollowUiLanguageAsync(language, changedUtc, cancellationToken);
}
