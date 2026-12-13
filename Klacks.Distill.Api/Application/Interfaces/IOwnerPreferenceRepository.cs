// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Self-committing access to the display preferences of one owner. Each save writes only its own column, so a theme saved on one device
/// never puts back an older language from another, and the other way round.
/// </summary>
public interface IOwnerPreferenceRepository
{
    /// <param name="ownerId">The owner the preferences belong to</param>
    /// <returns>The stored preferences, or null when none were stored yet</returns>
    Task<OwnerPreference?> FindAsync(int ownerId, CancellationToken cancellationToken);

    /// <summary>Changes the theme only; without a stored row it inserts one that holds only the theme.</summary>
    /// <param name="ownerId">The owner the preferences belong to</param>
    /// <param name="theme">A checked theme name</param>
    /// <param name="updatedUtc">Time of the change</param>
    Task SaveThemeAsync(int ownerId, string theme, DateTime updatedUtc, CancellationToken cancellationToken);

    /// <summary>Changes the UI language only; without a stored row it inserts one that holds only the language.</summary>
    /// <param name="ownerId">The owner the preferences belong to</param>
    /// <param name="uiLanguage">A checked UI language code</param>
    /// <param name="updatedUtc">Time of the change</param>
    Task SaveUiLanguageAsync(int ownerId, string uiLanguage, DateTime updatedUtc, CancellationToken cancellationToken);
}
