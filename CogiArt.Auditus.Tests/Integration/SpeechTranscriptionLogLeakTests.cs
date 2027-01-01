// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Mime;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using CogiArt.Common.Api.Llm.Clients;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech.Stt;
using CogiArt.Common.Api.Speech.Transcription;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services.Assistant.Pseudonymization;
using CogiArt.Auditus.Api.Infrastructure.Llm;
using CogiArt.Auditus.Tests.Api;
using CogiArt.Auditus.Tests.Application;
using CogiArt.Auditus.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// The runtime counterpart of the log rules for a dictation, on the composed application host with every log line of every category
/// captured: the recognition by a cloud provider (stored with its key, Auditus' <c>cloud-stt</c> client), the local cleanup and the AI
/// correction by a cloud model (stored with its key, Auditus' <c>llm</c> client, pseudonymised) run through success and every kind of
/// failure, and the providers' error answers carry a secret-looking string, the transcript, a name and a mail address. Only the
/// innermost handler of each client is a fake, so every class above it logs as in production. No log line and no logged exception
/// holds the transcript, a name or a mail address (raw or as a pseudonym token), a key or a provider's error answer, and the answer to
/// the browser holds no key and no error answer. Each case also proves that its path ran: the provider got its request and the
/// duration line was written.
/// </summary>
[TestFixture]
[NonParallelizable]
public partial class SpeechTranscriptionLogLeakTests
{
    private const string TranscribePath = "/api/speech/transcribe?language=de&correct=true";
    private const string SettingsPath = "/api/speech/settings";
    private const string ProvidersPath = "/api/llm/providers";
    private const string CleanupAddress = "http://127.0.0.1:18436/";
    private const string CloudProviderId = "openai";
    private const string CloudBaseUrl = "https://stt-cloud.test/v1/";
    private const string CloudSttKey = "sk-cloud-stt-key-marker-0e5d";
    private const string CorrectionProviderId = "groq";
    private const string CorrectionBaseUrl = "https://llm-cloud.test/openai/v1/";
    private const string CorrectionKey = "gsk-correction-key-marker-93b8";
    private const string CorrectionModelId = "correction-model";
    private const string TranscriptMarker = "dictation-marker-6a1f";
    private const string Heard = "Anna Meier schreibt an anna.meier@example.org wegen " + TranscriptMarker;
    private const string SecretMarker = "sk-live-provider-secret-c47e";
    private const string ErrorMarker = "provider-error-marker-2d90";
    private const string ErrorBody = "{\"error\":{\"message\":\"" + ErrorMarker + " " + SecretMarker + " " + Heard + "\"}}";
    private const string PromptTranscriptLine = "transcript:\n";
    private const string UnknownToken = "NAME-0099";
    private const string BearerScheme = "Bearer";

    private static readonly PseudonymDictionary People = PseudonymDictionary.Build(["Anna Meier", "Hans Müller"], [], []);
    private static readonly string[] Forbidden =
        ["Anna", "Meier", "anna.meier", "example.org", TranscriptMarker, CloudSttKey, CorrectionKey, SecretMarker, ErrorMarker];
    private static readonly string[] ForbiddenInAnswer = [CloudSttKey, CorrectionKey, SecretMarker, ErrorMarker];

    private readonly List<string> _modelBodies = [];
    private Func<HttpRequestMessage, Task<HttpResponseMessage>> _cloudAnswer = null!;
    private Func<HttpRequestMessage, Task<HttpResponseMessage>> _cleanupAnswer = null!;
    private Func<HttpRequestMessage, Task<HttpResponseMessage>> _modelAnswer = null!;
    private FuncHttpMessageHandler _cloud = null!;
    private FuncHttpMessageHandler _cleanup = null!;
    private FuncHttpMessageHandler _model = null!;
    private AuditusApiFactory _factory = null!;
    private HttpClient _client = null!;

    public enum Recognition
    {
        Ok,
        ServerErrorWithBody,
        UnauthorizedWithBody,
        BusyWithBody,
        NotJson,
        Throws,
    }

    public enum PostProcessing
    {
        None,
        Ok,
        ServerErrorWithBody,
        UnauthorizedWithBody,
        NotJson,
        Throws,
        UnknownToken,
    }

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _cloud = new FuncHttpMessageHandler((request, _) => _cloudAnswer(request));
        _cleanup = new FuncHttpMessageHandler((request, _) => _cleanupAnswer(request));
        _model = new FuncHttpMessageHandler((request, _) => _modelAnswer(request));
        _factory = new AuditusApiFactory(
            services =>
            {
                services.AddHttpClient(LlmHttpClientNames.CloudStt).ConfigurePrimaryHttpMessageHandler(() => _cloud);
                services.AddHttpClient(SpeechClientNames.LocalCleanup).ConfigurePrimaryHttpMessageHandler(() => _cleanup);
                services.AddHttpClient(LlmProviderFactory.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => _model);
                var dictionary = Substitute.For<IPseudonymDictionarySource>();
                dictionary.BuildAsync(Arg.Any<CancellationToken>()).Returns(People);
                services.RemoveAll<IPseudonymDictionarySource>();
                services.AddScoped(_ => dictionary);
            },
            settings: new Dictionary<string, string?> { [AuditusApiFactory.SpeechCleanupUrlKey] = CleanupAddress });
        _client = await _factory.CreateSignedInClientAsync();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _client.Dispose();
        _factory.Dispose();
        _cloud.Dispose();
        _cleanup.Dispose();
        _model.Dispose();
    }

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await StoreProviderAsync(CloudProviderId, CloudBaseUrl, CloudSttKey);
        await StoreProviderAsync(CorrectionProviderId, CorrectionBaseUrl, CorrectionKey);
        await using (var context = TestDatabase.CreateContext())
        {
            context.LlmModelSettings.Add(new LlmModelSetting
            {
                Id = Guid.NewGuid(), ModelId = CorrectionModelId, ModelName = CorrectionModelId, ApiModelId = CorrectionModelId,
                ProviderId = CorrectionProviderId, IsEnabled = true, IsDefault = true,
            });
            await context.SaveChangesAsync();
        }

        _cloud.Requests.Clear();
        _cleanup.Requests.Clear();
        _model.Requests.Clear();
        _modelBodies.Clear();
    }

    [Test]
    public async Task No_outcome_of_the_cloud_recognition_leaks_into_the_log([Values] Recognition recognition)
    {
        _cloudAnswer = _ => CloudAnswer(recognition);
        await SwitchAsync(correction: true, cleanup: false);
        _modelAnswer = request => ModelAnswerAsync(request, PostProcessing.Ok);

        var answer = await TranscribeAsync();

        _cloud.Requests.ShouldHaveSingleItem().RequestUri.ShouldBe(new Uri(CloudBaseUrl + "audio/transcriptions"));
        _model.Requests.Count.ShouldBe(recognition == Recognition.Ok ? 1 : 0);
        AssertNothingLeaked(answer);
    }

    [Test]
    public async Task No_outcome_of_the_ai_correction_leaks_into_the_log([Values] PostProcessing correction)
    {
        _cloudAnswer = _ => CloudAnswer(Recognition.Ok);
        _modelAnswer = request => ModelAnswerAsync(request, correction);
        await SwitchAsync(correction: correction != PostProcessing.None, cleanup: false);

        var answer = await TranscribeAsync();

        _cloud.Requests.Count.ShouldBe(1);
        _model.Requests.Count.ShouldBe(correction == PostProcessing.None ? 0 : 1);
        if (correction != PostProcessing.None)
        {
            AssertMaskedAndSentWithItsKeyOnly(_model.Requests.Single(), _modelBodies.Single());
        }

        AssertNothingLeaked(answer);
    }

    [Test]
    public async Task No_outcome_of_the_cleanup_leaks_into_the_log([Values] PostProcessing cleanup)
    {
        _cloudAnswer = _ => CloudAnswer(Recognition.Ok);
        _cleanupAnswer = request => CleanupAnswer(request, cleanup);
        await SwitchAsync(correction: false, cleanup: cleanup != PostProcessing.None);

        var answer = await TranscribeAsync();

        _cloud.Requests.Count.ShouldBe(1);
        _cleanup.Requests.Count(request => request.Method == HttpMethod.Post).ShouldBe(cleanup == PostProcessing.None ? 0 : 1);
        AssertNothingLeaked(answer);
    }

    private void AssertNothingLeaked(string answer)
    {
        _factory.Logs.Entries.Where(entry => entry.Template == SpeechDurationLog.Message).ShouldHaveSingleItem();
        var everything = string.Join("\n", _factory.Logs.AllText);
        foreach (var value in Forbidden)
        {
            everything.ShouldNotContain(value, Case.Insensitive);
        }

        PseudonymToken().Matches(everything).Select(match => match.Value).ShouldBeEmpty();
        foreach (var value in ForbiddenInAnswer)
        {
            answer.ShouldNotContain(value);
        }
    }

    private static void AssertMaskedAndSentWithItsKeyOnly(HttpRequestMessage request, string body)
    {
        request.RequestUri!.Host.ShouldBe(new Uri(CorrectionBaseUrl).Host);
        request.Headers.Authorization.ShouldBe(new AuthenticationHeaderValue(BearerScheme, CorrectionKey));
        foreach (var value in new[] { "Anna", "Meier", "anna.meier", "example.org", CloudSttKey })
        {
            body.ShouldNotContain(value, Case.Insensitive);
        }
    }

    private async Task StoreProviderAsync(string providerId, string baseUrl, string apiKey) =>
        (await _client.PostAsJsonAsync(ProvidersPath, new
        {
            providerId, providerName = providerId, apiKey, requiresApiKey = true, baseUrl, isEnabled = true, priority = 1,
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

    private async Task SwitchAsync(bool correction, bool cleanup) =>
        (await _client.PutAsJsonAsync(SettingsPath, new
        {
            engine = "LocalStt", aiCorrection = correction, cleanup, recognitionModel = SpeechModelIds.CloudOpenAi,
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

    private async Task<string> TranscribeAsync()
    {
        var content = new ByteArrayContent(TestWav.Pcm16Mono());
        content.Headers.ContentType = new MediaTypeHeaderValue(SpeechRules.WavMediaType);
        _factory.Logs.Clear();
        var response = await _client.PostAsync(TranscribePath, content);
        return await response.Content.ReadAsStringAsync();
    }

    private static Task<HttpResponseMessage> CloudAnswer(Recognition recognition) => recognition switch
    {
        Recognition.Ok => Answer(HttpStatusCode.OK, JsonSerializer.Serialize(new { text = Heard })),
        Recognition.ServerErrorWithBody => Answer(HttpStatusCode.InternalServerError, ErrorBody),
        Recognition.UnauthorizedWithBody => Answer(HttpStatusCode.Unauthorized, ErrorBody),
        Recognition.BusyWithBody => Answer(HttpStatusCode.TooManyRequests, ErrorBody),
        Recognition.NotJson => Answer(HttpStatusCode.OK, ErrorBody + "<"),
        _ => throw new HttpRequestException(ErrorBody + CloudSttKey),
    };

    private async Task<HttpResponseMessage> ModelAnswerAsync(HttpRequestMessage request, PostProcessing outcome)
    {
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync();
        lock (_modelBodies)
        {
            _modelBodies.Add(body);
        }

        var masked = AssistantWireTests.DecodedStrings(body)
            .Single(text => text.Contains(PromptTranscriptLine, StringComparison.Ordinal))
            .Split(PromptTranscriptLine)[1];
        return outcome switch
        {
            PostProcessing.Ok => await Completion(masked + "."),
            PostProcessing.UnknownToken => await Completion($"{masked} {UnknownToken}"),
            _ => await Failure(outcome),
        };
    }

    private static Task<HttpResponseMessage> CleanupAnswer(HttpRequestMessage request, PostProcessing outcome) =>
        request.Method != HttpMethod.Post
            ? Answer(HttpStatusCode.OK, string.Empty)
            : outcome switch
            {
                PostProcessing.Ok => Completion(Heard.Replace(" wegen ", " wegen der ", StringComparison.Ordinal)),
                PostProcessing.UnknownToken => Completion($"{Heard} {UnknownToken}"),
                _ => Failure(outcome),
            };

    private static Task<HttpResponseMessage> Failure(PostProcessing outcome) => outcome switch
    {
        PostProcessing.ServerErrorWithBody => Answer(HttpStatusCode.InternalServerError, ErrorBody),
        PostProcessing.UnauthorizedWithBody => Answer(HttpStatusCode.Unauthorized, ErrorBody),
        PostProcessing.NotJson => Answer(HttpStatusCode.OK, ErrorBody + "<"),
        _ => throw new HttpRequestException(ErrorBody + CorrectionKey),
    };

    private static Task<HttpResponseMessage> Completion(string content) =>
        Answer(HttpStatusCode.OK, JsonSerializer.Serialize(new
        {
            choices = new[] { new { index = 0, finish_reason = "stop", message = new { role = "assistant", content } } },
            usage = new { prompt_tokens = 40, completion_tokens = 12, total_tokens = 52 },
        }));

    private static Task<HttpResponseMessage> Answer(HttpStatusCode status, string body) =>
        Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, MediaTypeNames.Application.Json) });

    [GeneratedRegex(@"\b(?:NAME|MAIL|TEL|URL|IBAN|AHV|REF|ADDR)-\d{4}\b", RegexOptions.CultureInvariant)]
    private static partial Regex PseudonymToken();
}
