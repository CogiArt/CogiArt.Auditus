// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.Speech;

/// <summary>
/// Reads the answer of an OpenAI-compatible transcription route, for the local speech service and for a cloud provider: 429 is busy
/// (with its Retry-After in seconds, at most <see cref="SpeechRules.MaxRetryAfterSeconds"/>), any other error status is refused, a
/// success that is no JSON object with a text, or is over <see cref="SpeechRules.MaxServiceAnswerBytes"/>, is a bad answer.
/// </summary>
internal static class SpeechAnswerReader
{
    private const int ReadBufferBytes = 8 * 1024;

    private static ReadOnlySpan<byte> Utf8Bom => [0xEF, 0xBB, 0xBF];

    /// <param name="response">The answer of the service</param>
    internal static async Task<SpeechTranscriptionResult> ReadAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            return SpeechTranscriptionResult.Failed(SpeechFailureKind.Busy, RetryAfterSeconds(response));
        }

        if (!response.IsSuccessStatusCode)
        {
            return SpeechTranscriptionResult.Failed(SpeechFailureKind.Refused);
        }

        var body = await ReadCappedAsync(response.Content, cancellationToken);
        return body is not null && TryReadText(body, out var text)
            ? SpeechTranscriptionResult.Transcribed(text)
            : SpeechTranscriptionResult.Failed(SpeechFailureKind.BadAnswer);
    }

    private static int? RetryAfterSeconds(HttpResponseMessage response) =>
        response.Headers.RetryAfter?.Delta is { } delta
            ? (int)Math.Clamp(delta.TotalSeconds, 0, SpeechRules.MaxRetryAfterSeconds)
            : null;

    private static async Task<byte[]?> ReadCappedAsync(HttpContent content, CancellationToken cancellationToken)
    {
        await using var stream = await content.ReadAsStreamAsync(cancellationToken);
        using var collected = new MemoryStream();
        var buffer = new byte[ReadBufferBytes];
        int read;
        while ((read = await stream.ReadAsync(buffer, cancellationToken)) > 0)
        {
            if (collected.Length + read > SpeechRules.MaxServiceAnswerBytes)
            {
                return null;
            }

            collected.Write(buffer, 0, read);
        }

        return collected.ToArray();
    }

    private static bool TryReadText(byte[] body, out string text)
    {
        text = string.Empty;
        try
        {
            using var document = JsonDocument.Parse(body.AsMemory(body.AsSpan().StartsWith(Utf8Bom) ? Utf8Bom.Length : 0));
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty(LocalSttContract.TextProperty, out var property)
                || property.ValueKind != JsonValueKind.String)
            {
                return false;
            }

            text = property.GetString() ?? string.Empty;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
