// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Core;
using Klacks.Common.Api.Preferences;
using Klacks.Distill.Api.Application.Preferences;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Presentation.Security;

namespace Klacks.Distill.Api.Presentation.Hosting;

/// <summary>
/// Includes the Klacks.Common library (submodule <c>common/Klacks.Common</c>) for the owner's colour theme and UI language (slice 1 of
/// <c>docs/plans/2026-12-17-klacks-common-adoption.md</c>): the library's preferences area over <see cref="DistillDbContext"/>, with the
/// routes, JSON and table of Distill's former <c>PreferencesController</c>. Distill's ports are registered before the library, which
/// adds its defaults only where none exists: the owner is <see cref="DistillOwnerId"/>, a stored UI language lets the note language
/// follow (<see cref="NoteLanguageFollowsUiLanguage"/>), and the time is the application's <see cref="TimeProvider"/>, the one
/// <c>DistillClock</c> reads too. The speech and the LLM area stay switched off (Distill's own speech and LLM code serves them until
/// slices 2 to 4); <see cref="DistillDbContext"/> passes <see cref="KlacksCommonAreas.WithoutSpeech"/> to match, which the library's
/// start check compares. The routes get Distill's session rules by their kind (<see cref="KcEndpointKindPolicies"/>).
/// </summary>
public static class KlacksCommonSetup
{
    public static IServiceCollection AddDistillKlacksCommon(this IServiceCollection services)
    {
        services.AddScoped<ICurrentOwnerId, DistillOwnerId>();
        services.AddScoped<IUiLanguageChangedHook, NoteLanguageFollowsUiLanguage>();
        return services.AddKlacksCommon<DistillDbContext>(options =>
        {
            options.SupportedUiLanguages = UiLanguages.All;
            options.Speech.Enabled = false;
            options.Llm.Enabled = false;
        });
    }

    public static IEndpointRouteBuilder MapDistillKlacksCommon(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapKlacksCommonPreferences(KcEndpointKindPolicies.Apply);
}
