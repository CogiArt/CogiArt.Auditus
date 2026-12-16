// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Mime;
using System.Text;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Llm;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Api.Infrastructure.Speech;
using Klacks.Distill.Tests.Application;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The transcription call to a cloud provider: address, key and fields of the request per provider, the kinds of a failure, and that
/// neither the key nor the answer is logged. The provider is a fake HTTP handler; nothing leaves the process.
/// </summary>
[TestFixture]
public class CloudSttClientTests
{
    private const string ApiKey = "cloud-stt-key-7d2e";
    private const string BaseUrl = "https://llm.test/v1/";
    private const string AnswerMarker = "provider-words-marker-3b";

    private readonly DataProtectionSecretProtector _protector = new(new EphemeralDataProtectionProvider());
    private LogCapture _log = null!;
    private ServiceProvider _services = null!;

    [SetUp]
    public void SetUp()
    {
        _log = new LogCapture();
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.AddProvider(new CapturingLoggerProvider(_log)));
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        _services = services.BuildServiceProvider();
    }

    [TearDown]
    public async Task TearDown() => await _services.DisposeAsync();

    [TestCase(SpeechModelIds.CloudOpenAi, "gpt-transcribe", "languages[]")]
    [TestCase(SpeechModelIds.CloudMistral, "voxtral-mini-transcribe-3", "language")]
    [TestCase(SpeechModelIds.CloudGroq, "whisper-large-v3", "language")]
    public async Task The_recording_goes_to_the_stored_address_with_the_stored_key_the_model_and_the_language(
        string choice, string apiModelId, string languageField)
    {
        var handler = new RecordingHandler(() => Json(HttpStatusCode.OK, "{\"text\":\"Hallo\",\"usage\":{}}"));

        var result = await TranscribeAsync(handler, choice);

        result.Text.ShouldBe("Hallo");
        handler.Uri.ShouldBe(new Uri(BaseUrl + "audio/transcriptions"));
        handler.Authorization.ShouldBe($"Bearer {ApiKey}");
        handler.Fields.Keys.ShouldBe(["file", "model", languageField], ignoreOrder: true);
        handler.Fields["model"].ShouldBe(apiModelId);
        handler.Fields[languageField].ShouldBe("de");
    }

    [TestCase(HttpStatusCode.Unauthorized)]
    [TestCase(HttpStatusCode.Redirect)]
    [TestCase(HttpStatusCode.InternalServerError)]
    [TestCase(HttpStatusCode.OK)]
    [TestCase(HttpStatusCode.TooManyRequests)]
    public async Task An_error_status_or_an_answer_without_a_text_is_a_failure_and_its_words_are_not_logged(HttpStatusCode status)
    {
        var result = await TranscribeAsync(new RecordingHandler(() => Json(status, $"{{\"error\":\"{AnswerMarker}\"}}")), SpeechModelIds.CloudGroq);

        result.Failure.ShouldBe(SpeechFailureKind.CloudFailed);
        var logged = string.Join(Environment.NewLine, _log.AllText);
        logged.ShouldNotContain(AnswerMarker);
        logged.ShouldNotContain(ApiKey);
    }

    [Test]
    public async Task No_connection_is_a_failure_and_a_cancelled_call_is_a_cancellation()
    {
        var broken = new RecordingHandler(() => throw new HttpRequestException(AnswerMarker));

        (await TranscribeAsync(broken, SpeechModelIds.CloudGroq)).Failure.ShouldBe(SpeechFailureKind.CloudFailed);
        string.Join(Environment.NewLine, _log.AllText).ShouldNotContain(AnswerMarker);

        await Should.ThrowAsync<OperationCanceledException>(
            () => TranscribeAsync(broken, SpeechModelIds.CloudGroq, cancellationToken: new CancellationToken(canceled: true)));
    }

    [Test]
    public async Task An_answer_whose_body_never_ends_is_given_up_at_the_time_limit()
    {
        var time = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        var body = new StalledStream();
        var handler = new RecordingHandler(() => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(body) });

        var call = TranscribeAsync(handler, SpeechModelIds.CloudGroq, time: time);
        await body.Started.WaitAsync(TimeSpan.FromSeconds(30));
        time.Advance(TimeSpan.FromSeconds(SpeechRules.TranscribeTimeoutSeconds));

        (await call.WaitAsync(TimeSpan.FromSeconds(30))).Failure.ShouldBe(SpeechFailureKind.CloudFailed);
    }

    [Test]
    public async Task A_key_that_cannot_be_decrypted_sends_nothing_and_says_the_key_is_missing()
    {
        var handler = new RecordingHandler(() => Json(HttpStatusCode.OK, "{\"text\":\"x\"}"));
        var otherProtector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());

        var result = await TranscribeAsync(handler, SpeechModelIds.CloudGroq, otherProtector.Protect(ApiKey));

        result.Failure.ShouldBe(SpeechFailureKind.CloudKeyMissing);
        handler.Uri.ShouldBeNull();
    }

    [Test]
    public void The_real_client_follows_no_redirect_and_leaves_the_time_limit_to_the_call()
    {
        using var services = new ServiceCollection().AddCloudSttHttpClient().BuildServiceProvider();

        var handler = services.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(CloudSttClient.HttpClientName);
        while (handler is DelegatingHandler delegating)
        {
            handler = delegating.InnerHandler!;
        }

        ((SocketsHttpHandler)handler).AllowAutoRedirect.ShouldBeFalse();
        using var client = services.GetRequiredService<IHttpClientFactory>().CreateClient(CloudSttClient.HttpClientName);
        client.Timeout.ShouldBe(Timeout.InfiniteTimeSpan);
    }

    private Task<SpeechTranscriptionResult> TranscribeAsync(
        RecordingHandler handler, string choice, string? protectedKey = null, TimeProvider? time = null,
        CancellationToken cancellationToken = default)
    {
        var model = CloudSpeechModels.Find(choice)!;
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(CloudSttClient.HttpClientName).Returns(_ => new HttpClient(handler, disposeHandler: false));
        var providers = new LlmProviderFactory(
            _services, Substitute.For<IHttpClientFactory>(), Substitute.For<ILlmSettingsRepository>(), _protector, NullLogger<LlmProviderFactory>.Instance);
        var provider = new LlmProviderSetting
        {
            ProviderId = model.ProviderId, ProviderName = model.ProviderId, BaseUrl = BaseUrl, ApiVersion = "v1",
            ProtectedApiKey = protectedKey ?? _protector.Protect(ApiKey), RequiresApiKey = true, IsEnabled = true,
        };
        return new CloudSttClient(factory, providers, _services.GetRequiredService<ILogger<CloudSttClient>>(), time ?? TimeProvider.System)
            .TranscribeAsync(provider, model, TestWav.Pcm16Mono(), "de", cancellationToken);
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, MediaTypeNames.Application.Json) };

    private sealed class RecordingHandler(Func<HttpResponseMessage> answer) : HttpMessageHandler
    {
        internal Uri? Uri { get; private set; }

        internal string? Authorization { get; private set; }

        internal Dictionary<string, string> Fields { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Uri = request.RequestUri;
            Authorization = request.Headers.Authorization?.ToString();
            foreach (var part in (MultipartFormDataContent)request.Content!)
            {
                Fields[part.Headers.ContentDisposition!.Name!.Trim('"')] = await part.ReadAsStringAsync(cancellationToken);
            }

            return answer();
        }
    }

    private sealed class StalledStream : MemoryStream
    {
        private readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);

        internal Task Started => _started.Task;

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            _started.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return 0;
        }
    }
}
