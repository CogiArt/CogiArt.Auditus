// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Common.Api.Speech.Settings;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.Options;

namespace CogiArt.Auditus.Api.Presentation.Security;

/// <summary>
/// Reads the body of a change of the speech settings ahead of the route, with the options of the route, and rewinds it. Null for a
/// body that is not JSON, too large or cannot be read.
/// </summary>
internal static class SpeechSettingsBody
{
    public static async Task<SpeechSettingsInput?> ReadAsync(HttpContext http)
    {
        var request = http.Request;
        if (!request.HasJsonContentType())
        {
            return null;
        }

        request.EnableBuffering();
        var buffer = new byte[SpeechFieldLimits.MaxSettingsBodyBytes + 1];
        var length = await request.Body.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, http.RequestAborted);
        request.Body.Position = 0;
        if (length > SpeechFieldLimits.MaxSettingsBodyBytes)
        {
            return null;
        }

        var json = http.RequestServices.GetRequiredService<IOptions<JsonOptions>>().Value.SerializerOptions;
        try
        {
            return JsonSerializer.Deserialize<SpeechSettingsInput>(buffer.AsSpan(0, length), json);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
