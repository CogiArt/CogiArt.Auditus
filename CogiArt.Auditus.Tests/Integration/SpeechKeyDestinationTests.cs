// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.Speech.Install;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech.Status;
using CogiArt.Common.Api.Speech.Stt;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Tests.Api;
using CogiArt.Auditus.Tests.Application;
using CogiArt.Auditus.Tests.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// Where the keys of the speech area really go, on the composed application host with the application's own HTTP clients and handlers
/// (the library's clients of the local speech service and the cleanup service, Auditus' guarded <c>cloud-stt</c> and <c>llm</c>
/// clients) and every service on a real loopback port: the key of the local speech service goes only to the configured speech address,
/// the stored key of a cloud recognition provider only to that provider's stored address, the key of the correction model only to its
/// provider, and the cleanup service gets no key at all (it has none of its own, and never another one). A 301, 302, 303, 307 or 308
/// answer of any of them is not followed: the host it points to receives nothing. No key goes over plain http to a host that is not
/// this machine: such a stored provider is not used, such a speech address stops the start, such a cleanup address is never called.
/// The installation of a missing speech model carries the same key of the speech service and goes only there (the native server's
/// Klacks.Stt accepts nothing else); without a key (the owner's computer, the Windows installation) it is sent without any.
/// A recorder in front of every named client of the host answers every request to a host other than this machine itself.
/// </summary>
[TestFixture]
[NonParallelizable]
public class SpeechKeyDestinationTests
{
    private const string TranscribePath = "/api/speech/transcribe?language=de&correct=true";
    private const string SettingsPath = "/api/speech/settings";
    private const string ProvidersPath = "/api/llm/providers";
    private const string SpeechApiKeySetting = "Auditus:Speech:ApiKey";
    private const string InternalServiceHostSetting = "Auditus:Speech:InternalServiceHost";
    private const string InternalServiceHost = "auditus-stt";
    private const string LocalSttKey = "local-stt-key-marker-5c19";
    private const string CloudSttKey = "cloud-stt-key-marker-a2e4";
    private const string CorrectionKey = "correction-key-marker-7b30";
    private const string CloudProviderId = "openai";
    private const string CorrectionProviderId = "groq";
    private const string CorrectionModelId = "correction-model";
    private const string ProviderPath = "v1/";
    private const string Heard = "Bitte morgen um neun anrufen";
    private const string Bearer = "Bearer ";
    private const string ChatCompletionsRoute = "chat/completions";
    private const string LocationHeader = "Location";
    private const string RemoteCloudBaseUrl = "http://stt-cloud.test/v1/";
    private const string RemoteCorrectionBaseUrl = "http://llm-cloud.test/v1/";
    private const string RemoteCleanupUrl = "http://cleanup.example.org:8080/";

    private static readonly string[] Keys = [LocalSttKey, CloudSttKey, CorrectionKey];

    private readonly ConcurrentQueue<(HttpMethod Method, Uri Uri)> _outbound = [];
    private RecordingLoopbackServer _speech = null!;
    private RecordingLoopbackServer _cloud = null!;
    private RecordingLoopbackServer _correction = null!;
    private RecordingLoopbackServer _cleanup = null!;
    private RecordingLoopbackServer _elsewhere = null!;
    private AuditusApiFactory _factory = null!;
    private HttpClient _client = null!;

    public enum Role
    {
        LocalSpeech,
        CloudRecognition,
        Cleanup,
        Correction,
    }

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _speech = await RecordingLoopbackServer.StartAsync(Transcription);
        _cloud = await RecordingLoopbackServer.StartAsync(Transcription);
        _correction = await RecordingLoopbackServer.StartAsync(Completion);
        _cleanup = await RecordingLoopbackServer.StartAsync(Completion);
        _elsewhere = await RecordingLoopbackServer.StartAsync(Transcription);
        _factory = CreateFactory(_speech.Address, new Dictionary<string, string?>
        {
            [SpeechApiKeySetting] = LocalSttKey,
            [AuditusApiFactory.SpeechCleanupUrlKey] = _cleanup.Address,
        });
        _client = await _factory.CreateSignedInClientAsync();
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
    {
        _client.Dispose();
        _factory.Dispose();
        foreach (var server in Servers)
        {
            await server.DisposeAsync();
        }
    }

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await StoreProviderAsync(CloudProviderId, _cloud.Address + ProviderPath, CloudSttKey);
        await StoreProviderAsync(CorrectionProviderId, _correction.Address + ProviderPath, CorrectionKey);
        await StoreDefaultModelAsync();
        _speech.Answer = Transcription;
        _cloud.Answer = Transcription;
        _correction.Answer = Completion;
        _cleanup.Answer = Completion;
        foreach (var server in Servers)
        {
            server.Clear();
        }

        _outbound.Clear();
    }

    [Test]
    public async Task The_local_speech_key_goes_only_to_the_speech_service_and_the_correction_key_only_to_its_provider()
    {
        await SwitchAsync(SpeechModelIds.Recognition, correction: true, cleanup: true);

        var response = await TranscribeAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        _speech.Received.ShouldHaveSingleItem().Authorization.ShouldBe(Bearer + LocalSttKey);
        _cleanup.Received.ShouldHaveSingleItem().Authorization.ShouldBeEmpty();
        _correction.Received.ShouldHaveSingleItem().Authorization.ShouldBe(Bearer + CorrectionKey);
        _cloud.Received.ShouldBeEmpty();
        AssertEveryKeyStaysWithItsOwner();
    }

    [Test]
    public async Task The_cloud_key_goes_only_to_the_stored_address_of_its_provider_and_never_to_the_local_service()
    {
        await SwitchAsync(SpeechModelIds.CloudOpenAi, correction: false, cleanup: false);

        var response = await TranscribeAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var request = _cloud.Received.ShouldHaveSingleItem();
        request.PathAndQuery.ShouldBe("/v1/audio/transcriptions");
        request.Authorization.ShouldBe(Bearer + CloudSttKey);
        _speech.Received.ShouldBeEmpty();
        AssertEveryKeyStaysWithItsOwner();
    }

    [Test]
    [Combinatorial]
    public async Task A_redirect_of_any_service_is_not_followed_and_the_host_it_points_to_receives_nothing(
        [Values] Role role,
        [Values(HttpStatusCode.MovedPermanently, HttpStatusCode.Found, HttpStatusCode.SeeOther, HttpStatusCode.TemporaryRedirect, HttpStatusCode.PermanentRedirect)] HttpStatusCode status)
    {
        var redirecting = ServerOf(role);
        redirecting.Answer = (_, response) => Redirect(response, status, $"http://localhost:{_elsewhere.Port}/{role}");
        await SwitchAsync(
            role == Role.CloudRecognition ? SpeechModelIds.CloudOpenAi : SpeechModelIds.Recognition,
            correction: role == Role.Correction,
            cleanup: role == Role.Cleanup);

        var response = await TranscribeAsync();

        redirecting.Received.Count.ShouldBe(1);
        _elsewhere.Received.ShouldBeEmpty();
        if (role is Role.LocalSpeech or Role.CloudRecognition)
        {
            response.StatusCode.ShouldNotBe(HttpStatusCode.OK);
        }
        else
        {
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("text").GetString().ShouldBe(Heard);
        }

        AssertEveryKeyStaysWithItsOwner();
    }

    [Test]
    public async Task A_cloud_provider_stored_with_a_key_over_plain_http_to_another_host_is_never_called()
    {
        await SwitchAsync(SpeechModelIds.CloudOpenAi, correction: false, cleanup: false);
        await MoveProviderAsync(CloudProviderId, RemoteCloudBaseUrl);
        _outbound.Clear();

        var response = await TranscribeAsync();

        response.StatusCode.ShouldNotBe(HttpStatusCode.OK);
        _outbound.ShouldBeEmpty();
        _speech.Received.ShouldBeEmpty();
        _cloud.Received.ShouldBeEmpty();
    }

    [Test]
    public async Task A_correction_model_whose_provider_holds_a_key_over_plain_http_to_another_host_is_never_called()
    {
        await SwitchAsync(SpeechModelIds.Recognition, correction: true, cleanup: false);
        await MoveProviderAsync(CorrectionProviderId, RemoteCorrectionBaseUrl);
        _outbound.Clear();

        var response = await TranscribeAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        _outbound.Select(request => request.Uri.Host).ShouldAllBe(host => host == IPAddress.Loopback.ToString());
        _speech.Received.ShouldHaveSingleItem();
        _correction.Received.ShouldBeEmpty();
    }

    [TestCase("http://stt.example.org:5095/")]
    [TestCase("http://192.168.1.20:5095/")]
    [TestCase("http://other-stt/")]
    [TestCase("http://auditus-stt.example.org/")]
    public void A_speech_address_over_plain_http_to_another_host_stops_the_start_even_with_a_key(string address)
    {
        using var factory = CreateFactory(address, new Dictionary<string, string?>
        {
            [SpeechApiKeySetting] = LocalSttKey,
            [InternalServiceHostSetting] = InternalServiceHost,
        });

        var exception = Should.Throw<OptionsValidationException>(() => factory.CreateClient());

        exception.Message.ShouldContain(SpeechServiceOptions.InvalidAddressMessage);
        exception.ToString().ShouldNotContain(LocalSttKey);
    }

    [Test]
    public async Task The_installation_of_a_missing_model_carries_the_speech_key_and_goes_only_to_the_speech_service()
    {
        await SwitchAsync(SpeechModelIds.Recognition, correction: false, cleanup: false);
        _speech.Answer = NoModelInstalledYet;

        var state = await InstallOnceAsync(_factory);

        state.ShouldBe(SpeechModelInstallState.Ready);
        var installs = _speech.Received.Where(request => request.Method == HttpMethods.Post).ToList();
        installs.ShouldNotBeEmpty();
        installs.ShouldAllBe(request => request.Authorization == Bearer + LocalSttKey);
        AssertEveryKeyStaysWithItsOwner();
    }

    [Test]
    public async Task Without_a_speech_key_a_missing_model_is_installed_without_any_key()
    {
        using var factory = CreateFactory(_speech.Address, new Dictionary<string, string?>());
        using var client = await factory.CreateSignedInClientAsync();
        await SwitchAsync(client, SpeechModelIds.Recognition, correction: false, cleanup: false);
        _speech.Answer = NoModelInstalledYet;
        _speech.Clear();

        var state = await InstallOnceAsync(factory);

        state.ShouldBe(SpeechModelInstallState.Ready);
        var installs = _speech.Received.Where(request => request.Method == HttpMethods.Post).ToList();
        installs.ShouldNotBeEmpty();
        _speech.Received.ShouldAllBe(request => request.Authorization.Length == 0);
        _outbound.Select(request => request.Uri.Host).ShouldAllBe(host => host == IPAddress.Loopback.ToString());
    }

    [Test]
    public async Task A_cleanup_address_on_another_host_is_never_called()
    {
        using var factory = CreateFactory(_speech.Address, new Dictionary<string, string?>
        {
            [SpeechApiKeySetting] = LocalSttKey,
            [AuditusApiFactory.SpeechCleanupUrlKey] = RemoteCleanupUrl,
        });
        using var client = await factory.CreateSignedInClientAsync();
        (await client.PutAsJsonAsync(SettingsPath, new { engine = "LocalStt", aiCorrection = false, cleanup = true })).EnsureSuccessStatusCode();
        _outbound.Clear();

        var response = await TranscribeAsync(client);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        _outbound.Select(request => request.Uri.Host).ShouldAllBe(host => host == IPAddress.Loopback.ToString());
        _speech.Received.ShouldHaveSingleItem().Authorization.ShouldBe(Bearer + LocalSttKey);
        _cleanup.Received.ShouldBeEmpty();
    }

    private IEnumerable<RecordingLoopbackServer> Servers => [_speech, _cloud, _correction, _cleanup, _elsewhere];

    private RecordingLoopbackServer ServerOf(Role role) => role switch
    {
        Role.LocalSpeech => _speech,
        Role.CloudRecognition => _cloud,
        Role.Cleanup => _cleanup,
        _ => _correction,
    };

    private void AssertEveryKeyStaysWithItsOwner()
    {
        var owners = new Dictionary<RecordingLoopbackServer, string?>
        {
            [_speech] = LocalSttKey,
            [_cloud] = CloudSttKey,
            [_correction] = CorrectionKey,
            [_cleanup] = null,
            [_elsewhere] = null,
        };
        foreach (var (server, ownKey) in owners)
        {
            foreach (var request in server.Received)
            {
                foreach (var key in Keys.Where(key => key != ownKey))
                {
                    request.Everything.ShouldNotContain(key);
                }
            }
        }

        _outbound.Select(request => request.Uri.Host).ShouldAllBe(host => host == IPAddress.Loopback.ToString());
    }

    private AuditusApiFactory CreateFactory(string speechAddress, IReadOnlyDictionary<string, string?> settings) =>
        new(
            services => services.ConfigureAll<HttpClientFactoryOptions>(options =>
                options.HttpMessageHandlerBuilderActions.Add(builder =>
                    builder.AdditionalHandlers.Add(new OutboundRecordingHandler(_outbound, AnswerForOtherHosts)))),
            speechServiceUrl: speechAddress,
            settings: settings,
            realSpeechClient: true);

    private static HttpResponseMessage? AnswerForOtherHosts(HttpRequestMessage request) =>
        request.RequestUri!.IsLoopback ? null : new HttpResponseMessage(HttpStatusCode.InternalServerError);

    private async Task StoreProviderAsync(string providerId, string baseUrl, string apiKey) =>
        (await _client.PostAsJsonAsync(ProvidersPath, new
        {
            providerId, providerName = providerId, apiKey, requiresApiKey = true, baseUrl, isEnabled = true, priority = 1,
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

    private static async Task MoveProviderAsync(string providerId, string baseUrl)
    {
        await using var context = TestDatabase.CreateContext();
        var provider = context.LlmProviderSettings.Single(setting => setting.ProviderId == providerId);
        provider.BaseUrl = baseUrl;
        await context.SaveChangesAsync();
    }

    private static async Task StoreDefaultModelAsync()
    {
        await using var context = TestDatabase.CreateContext();
        context.LlmModelSettings.Add(new LlmModelSetting
        {
            Id = Guid.NewGuid(), ModelId = CorrectionModelId, ModelName = CorrectionModelId, ApiModelId = CorrectionModelId,
            ProviderId = CorrectionProviderId, IsEnabled = true, IsDefault = true,
        });
        await context.SaveChangesAsync();
    }

    private Task SwitchAsync(string recognitionModel, bool correction, bool cleanup) => SwitchAsync(_client, recognitionModel, correction, cleanup);

    private static async Task SwitchAsync(HttpClient client, string recognitionModel, bool correction, bool cleanup) =>
        (await client.PutAsJsonAsync(SettingsPath, new { engine = "LocalStt", aiCorrection = correction, cleanup, recognitionModel }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

    private Task<HttpResponseMessage> TranscribeAsync() => TranscribeAsync(_client);

    private static Task<HttpResponseMessage> TranscribeAsync(HttpClient client)
    {
        var content = new ByteArrayContent(TestWav.Pcm16Mono());
        content.Headers.ContentType = new MediaTypeHeaderValue(SpeechRules.WavMediaType);
        return client.PostAsync(TranscribePath, content);
    }

    private static async Task<SpeechModelInstallState> InstallOnceAsync(AuditusApiFactory factory)
    {
        factory.Services.GetRequiredService<SpeechModelInstallStatus>().Request([SpeechModelIds.Recognition, SpeechModelIds.Voice]);
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<SpeechModelInstaller>().RunOnceAsync(CancellationToken.None);
    }

    private static Task NoModelInstalledYet(RecordedHttpRequest request, HttpResponse response) =>
        request.Method == HttpMethods.Get ? response.WriteAsJsonAsync(new { data = Array.Empty<object>() }) : Task.CompletedTask;

    private static Task Transcription(RecordedHttpRequest request, HttpResponse response) =>
        response.WriteAsJsonAsync(new { text = Heard });

    private static Task Completion(RecordedHttpRequest request, HttpResponse response) =>
        request.PathAndQuery.EndsWith(ChatCompletionsRoute, StringComparison.Ordinal)
            ? response.WriteAsJsonAsync(new
            {
                choices = new[] { new { index = 0, finish_reason = "stop", message = new { role = "assistant", content = Heard } } },
                usage = new { prompt_tokens = 40, completion_tokens = 12, total_tokens = 52 },
            })
            : Task.CompletedTask;

    private static Task Redirect(HttpResponse response, HttpStatusCode status, string location)
    {
        response.StatusCode = (int)status;
        response.Headers[LocationHeader] = location;
        return Task.CompletedTask;
    }
}
