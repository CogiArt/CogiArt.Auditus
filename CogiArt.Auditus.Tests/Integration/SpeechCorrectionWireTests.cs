// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using CogiArt.Common.Api.Speech.Stt;
using CogiArt.Common.Api.Speech.Transcription;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services.Assistant.Pseudonymization;
using CogiArt.Auditus.Api.Infrastructure.Services.Assistant.Providers.Generic;
using CogiArt.Auditus.Tests.Api;
using CogiArt.Auditus.Tests.Application;
using CogiArt.Auditus.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// What really leaves the process when a dictation is corrected by a cloud model, on the composed application host (the CogiArt.Common
/// library's speech area with Auditus' ports): the recognised text holds a person of the pseudonym dictionary and an e-mail address,
/// the default model is a cloud model behind a real OpenAI-compatible provider, and a recorder stands in for the model's server. The
/// recorded request holds neither the name nor the address in any form, only their tokens; the answer comes back with the real
/// values restored and the outcome <c>corrected</c>. An answer that holds a token the dictation never had is refused
/// (<c>uncorrected-error</c>) and the text stays as recognised.
/// </summary>
[TestFixture]
public partial class SpeechCorrectionWireTests
{
    private const string TranscribePath = "/api/speech/transcribe?language=de&correct=true";
    private const string SettingsPath = "/api/speech/settings";
    private const string ServiceAddress = "https://stt.example.org:8443/base/";
    private const string ModelId = "cloud-model";
    private const string CloudBaseUrl = "https://llm.example.com/v1/";
    private const string Heard = "Anna Meier schreibt an anna.meier@example.org wegen der Rechnung";
    private const string TranscriptMarker = "transcript:\n";
    private const string UnknownToken = "NAME-0099";

    private static readonly PseudonymDictionary People = PseudonymDictionary.Build(["Anna Meier", "Hans Müller"], [], []);
    private static readonly string[] Forbidden = ["Anna", "Meier", "anna.meier", "example.org"];

    private readonly ConcurrentQueue<string> _bodies = [];
    private Func<string, string> _answer = transcript => transcript + ".";
    private FakeLocalSttService _stt = null!;
    private AuditusApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _stt = new FakeLocalSttService((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(new { text = Heard }), Encoding.UTF8, "application/json"),
            }));
        var model = AssistantWireTests.CreateProvider(typeof(GenericOpenAICompatibleProvider), "groq", new ModelServer(_bodies, () => _answer));
        _factory = new AuditusApiFactory(
            services =>
            {
                services.AddHttpClient(SpeechClientNames.LocalStt).ConfigurePrimaryHttpMessageHandler(() => _stt);
                var providers = Substitute.For<ILlmProviderFactory>();
                providers.ResolveDefaultAsync(Arg.Any<CancellationToken>()).Returns(new ConfiguredLlm(model, ModelId, CloudBaseUrl));
                services.RemoveAll<ILlmProviderFactory>();
                services.AddScoped(_ => providers);
                var dictionary = Substitute.For<IPseudonymDictionarySource>();
                dictionary.BuildAsync(Arg.Any<CancellationToken>()).Returns(People);
                services.RemoveAll<IPseudonymDictionarySource>();
                services.AddScoped(_ => dictionary);
            },
            speechServiceUrl: ServiceAddress);
        _client = await _factory.CreateSignedInClientAsync();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _client.Dispose();
        _factory.Dispose();
        _stt.Dispose();
    }

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _bodies.Clear();
        _answer = transcript => transcript + ".";
        (await _client.PutAsJsonAsync(SettingsPath, new { engine = "LocalStt", aiCorrection = true })).StatusCode
            .ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task The_cloud_model_sees_only_tokens_and_the_answer_comes_back_with_the_real_values()
    {
        var body = await TranscribeAsync();

        var sent = _bodies.ToArray().ShouldHaveSingleItem();
        foreach (var value in Forbidden)
        {
            sent.ShouldNotContain(value, Case.Insensitive);
            AssistantWireTests.DecodedStrings(sent).Where(text => text.Contains(value, StringComparison.OrdinalIgnoreCase)).ShouldBeEmpty(value);
        }

        MaskedTranscript().IsMatch(Transcript(sent)).ShouldBeTrue(Transcript(sent));
        body.GetProperty("text").GetString().ShouldBe(Heard + ".");
        body.GetProperty("correction").GetString().ShouldBe(SpeechCorrectionOutcomes.Corrected);
    }

    [Test]
    public async Task An_answer_with_a_token_the_dictation_never_had_is_refused_and_the_text_stays_as_recognised()
    {
        _answer = transcript => $"{transcript} {UnknownToken}";

        var body = await TranscribeAsync();

        _bodies.Count.ShouldBe(1);
        body.GetProperty("text").GetString().ShouldBe(Heard);
        body.GetProperty("correction").GetString().ShouldBe(SpeechCorrectionOutcomes.UncorrectedError);
    }

    private async Task<JsonElement> TranscribeAsync()
    {
        var content = new ByteArrayContent(TestWav.Pcm16Mono());
        content.Headers.ContentType = new MediaTypeHeaderValue(SpeechRules.WavMediaType);
        var response = await _client.PostAsync(TranscribePath, content);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
    }

    private static string Transcript(string requestBody) =>
        AssistantWireTests.DecodedStrings(requestBody)
            .Single(text => text.Contains(TranscriptMarker, StringComparison.Ordinal))
            .Split(TranscriptMarker)[1];

    [GeneratedRegex(@"^NAME-\d{4} schreibt an MAIL-\d{4} wegen der Rechnung$")]
    private static partial Regex MaskedTranscript();

    private sealed class ModelServer(ConcurrentQueue<string> bodies, Func<Func<string, string>> answer) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
            bodies.Enqueue(body);
            var reply = answer()(Transcript(body));
            var completion = new
            {
                choices = new[] { new { index = 0, message = new { role = "assistant", content = reply }, finish_reason = "stop" } },
                usage = new { prompt_tokens = 40, completion_tokens = 12, total_tokens = 52 },
            };
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(completion), Encoding.UTF8, "application/json"),
            };
        }
    }
}
