// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Http.Headers;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Llm;

namespace Klacks.Distill.Api.Infrastructure.Speech;

/// <summary>
/// Sends a recording to the transcription route of the cloud provider the owner chose: one multipart POST (the audio, the model, the
/// language) to the stored address with the stored key, through a client that follows no redirect and reaches no private address the
/// owner did not approve. Never retried and never sent to another provider or to the local service instead. The time limit covers the whole
/// call, the answer included. Every failure is <see cref="SpeechFailureKind.CloudFailed"/>, also a 429, which a provider gives for an
/// empty credit too; a key that cannot be decrypted is
/// <see cref="SpeechFailureKind.CloudKeyMissing"/>. Only the provider id, the status and the kind of a failure are logged: never the
/// audio, the key, the answer or an exception text.
/// </summary>
/// <param name="httpClientFactory">Supplies the client of the cloud recognition</param>
/// <param name="providers">Sets address and key of a stored provider on the client</param>
/// <param name="logger">Receives the kind of a failure</param>
/// <param name="time">Times the limit of a call</param>
public sealed class CloudSttClient(
    IHttpClientFactory httpClientFactory, LlmProviderFactory providers, ILogger<CloudSttClient> logger, TimeProvider time) : ICloudSttClient
{
    public const string HttpClientName = "cloud-stt";

    private const string Route = "audio/transcriptions";

    public async Task<SpeechTranscriptionResult> TranscribeAsync(
        LlmProviderSetting provider, CloudSpeechModel model, byte[] wav, string language, CancellationToken cancellationToken)
    {
        using var client = httpClientFactory.CreateClient(HttpClientName);
        if (providers.CreateProvider(provider, client) is null || client.BaseAddress is not { } address)
        {
            return SpeechTranscriptionResult.Failed(SpeechFailureKind.CloudKeyMissing);
        }

        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(SpeechRules.TranscribeTimeoutSeconds), time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        try
        {
            using var content = new MultipartFormDataContent();
            var audio = new ByteArrayContent(wav);
            audio.Headers.ContentType = new MediaTypeHeaderValue(SpeechRules.WavMediaType);
            content.Add(audio, LocalSttContract.FileField, LocalSttContract.FileName);
            content.Add(new StringContent(model.ApiModelId), LocalSttContract.ModelField);
            content.Add(new StringContent(language), model.LanguageField);
            using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(address, Route)) { Content = content };
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, linked.Token);
            var result = await SpeechAnswerReader.ReadAsync(response, linked.Token);
            if (result.Failure is null)
            {
                return result;
            }

            logger.LogWarning("The recognition of provider {ProviderId} answered {StatusCode} ({Kind})", provider.ProviderId, (int)response.StatusCode, result.Failure);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            logger.LogWarning("The recognition of provider {ProviderId} gave no answer ({ExceptionType})", provider.ProviderId, exception.GetType().Name);
        }

        return SpeechTranscriptionResult.Failed(SpeechFailureKind.CloudFailed);
    }
}
