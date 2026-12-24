// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech.Voice;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.Options;

namespace CogiArt.Auditus.Api.Presentation.Security;

/// <summary>
/// Endpoint filter of the spoken-replies switch: a session restricted to the recovery way passes only with a body that switches spoken
/// replies off. Every other request of such a session, a body that cannot be read included, is answered like a route that needs an
/// unrestricted session. The body is read with the options of the route and rewound for it.
/// </summary>
public static class SwitchingOffOnlyFilter
{
    public static async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        if (OwnerSessionFeature.Of(http) is { RecoveryRestricted: false } || await SwitchesOffAsync(http))
        {
            return await next(context);
        }

        http.Response.Headers[UnrestrictedSessionRequirement.ResponseHeaderName] = UnrestrictedSessionRequirement.ResponseHeaderValue;
        return Results.StatusCode(StatusCodes.Status403Forbidden);
    }

    private static async Task<bool> SwitchesOffAsync(HttpContext http)
    {
        var request = http.Request;
        if (!request.HasJsonContentType())
        {
            return false;
        }

        request.EnableBuffering();
        var buffer = new byte[SpeechFieldLimits.MaxSettingsBodyBytes + 1];
        var length = await request.Body.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, http.RequestAborted);
        request.Body.Position = 0;
        if (length > SpeechFieldLimits.MaxSettingsBodyBytes)
        {
            return false;
        }

        var json = http.RequestServices.GetRequiredService<IOptions<JsonOptions>>().Value.SerializerOptions;
        try
        {
            return JsonSerializer.Deserialize<SpokenRepliesInput>(buffer.AsSpan(0, length), json) is { SpokenReplies: false };
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
