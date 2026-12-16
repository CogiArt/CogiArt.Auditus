// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Http.Headers;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.Speech;

/// <summary>
/// Talks to the local speech service (Klacks.Stt) through its named client (no redirects, no log lines of its own). A transcription is
/// one multipart POST (the audio as <c>file</c>, the <c>language</c>, the <c>model</c>) with the configured key of the service, if any (added by <see cref="LocalSttApiKeyHandler"/>), and
/// never any browser header (the service refuses a request that carries an <c>Origin</c>), limited to
/// <see cref="SpeechRules.TranscribeTimeoutSeconds"/> seconds. The answer is read only up to <see cref="SpeechRules.MaxServiceAnswerBytes"/>:
/// 429 is busy (with its Retry-After in seconds, at most <see cref="SpeechRules.MaxRetryAfterSeconds"/>), any other error status
/// (a redirect included, it is not followed) is refused, a success whose body is no JSON object with a text is a bad answer, and no
/// answer (connection failure, break while reading, time out) is unreachable. The health check is one GET of <c>health</c> without reading
/// the body, limited to <see cref="SpeechRules.HealthTimeoutSeconds"/> seconds. A caller that cancels gets the
/// cancellation, not a failure. Only the kind of a failure is logged: never the audio, the address, the answer or an exception text.
/// </summary>
/// <param name="httpClientFactory">Supplies the client of the speech service</param>
/// <param name="logger">Receives the kind of a failure</param>
/// <param name="time">Times the limits of a call</param>
public sealed class LocalSttClient(IHttpClientFactory httpClientFactory, ILogger<LocalSttClient> logger, TimeProvider time) : ILocalSttClient
{
    private const string AudioMediaType = SpeechRules.WavMediaType;

    public async Task<SpeechTranscriptionResult> TranscribeAsync(
        string serviceUrl, byte[] wav, string language, string model, CancellationToken cancellationToken)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(SpeechRules.TranscribeTimeoutSeconds), time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        try
        {
            using var client = httpClientFactory.CreateClient(LocalSttContract.HttpClientName);
            using var content = new MultipartFormDataContent();
            var audio = new ByteArrayContent(wav);
            audio.Headers.ContentType = new MediaTypeHeaderValue(AudioMediaType);
            content.Add(audio, LocalSttContract.FileField, LocalSttContract.FileName);
            content.Add(new StringContent(language), LocalSttContract.LanguageField);
            content.Add(new StringContent(model), LocalSttContract.ModelField);
            using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(new Uri(serviceUrl), LocalSttContract.TranscriptionsRoute))
            {
                Content = content,
            };
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, linked.Token);
            return await SpeechAnswerReader.ReadAsync(response, linked.Token);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogInformation("The local speech service did not answer a transcription ({ExceptionType})", exception.GetType().Name);
            return SpeechTranscriptionResult.Failed(SpeechFailureKind.Unreachable);
        }
    }

    public async Task<SpeechFailureKind?> CheckHealthAsync(string serviceUrl, CancellationToken cancellationToken)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(SpeechRules.HealthTimeoutSeconds), time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        try
        {
            using var client = httpClientFactory.CreateClient(LocalSttContract.HttpClientName);
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(new Uri(serviceUrl), LocalSttContract.HealthRoute));
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, linked.Token);
            return response.IsSuccessStatusCode ? null : SpeechFailureKind.Refused;
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogInformation("The local speech service did not answer the health check ({ExceptionType})", exception.GetType().Name);
            return SpeechFailureKind.Unreachable;
        }
    }
}
