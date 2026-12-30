// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech.Shared.Consent;

namespace CogiArt.Auditus.Api.Presentation.Security;

/// <summary>
/// Refuses a change of the own voice while the voice of the shared settings applies: it would be stored and not heard. The answer is
/// the library's for settings that are managed elsewhere, so its card puts the choice back and says so. A body that names no other
/// voice than the stored one passes, and so does one the library refuses itself.
/// </summary>
public static class SharedVoiceFilter
{
    public static async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        return await ChangesVoiceAsync(http)
            ? Results.Problem(statusCode: StatusCodes.Status409Conflict, title: SpeechErrorTexts.ManagedElsewhereTitle)
            : await next(context);
    }

    private static async Task<bool> ChangesVoiceAsync(HttpContext http)
    {
        var services = http.RequestServices;
        if ((await SpeechSettingsBody.ReadAsync(http))?.ReplyVoice is not { } voice
            || !SpeechVoiceIds.All.Contains(voice, StringComparer.Ordinal)
            || await services.GetRequiredService<IHouseVoice>().CurrentAsync(http.RequestAborted) is null)
        {
            return false;
        }

        var stored = await services.GetRequiredService<SharedSpeechConsentService>().StoredChoiceAsync(http.RequestAborted);
        return !string.Equals(voice, services.GetRequiredService<LocalSpeechTarget>().Resolve(stored).ReplyVoice, StringComparison.Ordinal);
    }
}
