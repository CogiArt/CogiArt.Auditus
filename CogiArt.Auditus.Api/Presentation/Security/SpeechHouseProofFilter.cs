// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Common.Api.Speech.Cloud;
using CogiArt.Common.Api.Speech.Settings;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.Options;

namespace CogiArt.Auditus.Api.Presentation.Security;

/// <summary>
/// The proof step (<see cref="AuditusHouseProofGate"/>) of a change of the library's speech settings. A derived session takes it when the
/// change may send speech, or its text for the AI correction, somewhere it does not go now: a cloud model that is not in use, the AI
/// correction switched on, or a host named in the request (that agrees to a cloud service). This asks more often than the library would (it
/// does not look at where the default model is), never less. Switching speech off stays free, and a body that cannot be read takes the step.
/// </summary>
public static class SpeechHouseProofFilter
{
    public static async ValueTask<object?> SettingsAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        if (OwnerSessionFeature.Of(http) is { AuthMethod: OwnerAuthMethod.House or OwnerAuthMethod.EmergencyLink } && await SendsAnewAsync(http)
            && await RefusalAsync(http) is { } refused)
        {
            return refused;
        }

        return await next(context);
    }

    private static async Task<IResult?> RefusalAsync(HttpContext http) =>
        await http.RequestServices.GetRequiredService<AuditusHouseProofGate>().RefusalAsync(http) is { } status
            ? Results.StatusCode(status)
            : null;

    private static async Task<bool> SendsAnewAsync(HttpContext http)
    {
        // The whole body is read before the other app is asked, so its answer does not grow old while a slow request still arrives.
        if (await ReadAsync(http) is not { } input)
        {
            return true;
        }

        if (input.Engine == SpeechEngine.None)
        {
            return false;
        }

        var current = await http.RequestServices.GetRequiredService<SpeechSettingsService>().GetAsync(http.RequestAborted);
        if (input.RecognitionHost is not null)
        {
            return true;
        }

        var on = current.Engine != SpeechEngine.None;
        var model = input.RecognitionModel ?? current.RecognitionModel;
        return (CloudSpeechModels.Find(model) is not null && !(on && string.Equals(current.RecognitionModel, model, StringComparison.Ordinal)))
            || ((input.AiCorrection ?? current.AiCorrection) && !(on && current.AiCorrection));
    }

    private static async Task<SpeechSettingsInput?> ReadAsync(HttpContext http)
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
