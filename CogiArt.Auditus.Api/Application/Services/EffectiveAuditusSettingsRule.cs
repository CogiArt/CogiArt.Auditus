// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>
/// Merges the stored settings row over the configuration: a stored value wins, a missing one follows the configuration, and a language
/// that is not a short language code becomes the default.
/// </summary>
internal static class EffectiveAuditusSettingsRule
{
    /// <param name="stored">The stored row; null when nothing is stored</param>
    /// <param name="options">The configured fallback values</param>
    internal static EffectiveAuditusSettings Resolve(AuditusSetting? stored, AuditusOptions options) =>
        new(
            NoteLanguageRule.Resolve(stored?.NoteLanguage ?? options.NoteLanguage),
            stored?.DailyTokenBudget ?? options.DailyTokenBudget,
            stored?.StartGreeting ?? StartGreetingMode.Model,
            stored?.BriefingSentence ?? true,
            BriefingPauseRule.Resolve(stored?.BriefingPauseHours));
}
