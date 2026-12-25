// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Auditus.Tests.Api;
using CogiArt.Auditus.Tests.Application;
using CogiArt.Common.Api.Speech;
using CogiArt.Common.Api.Speech.Install;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech.Status;
using CogiArt.Common.Api.Speech.Stt;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// No speech model is downloaded without the owner's yes (owner decision 2026-12-25). Auditus runs here with the library's real
/// installer and speech client against a speech service on the loopback interface that only records: nothing is ever fetched. The
/// address and the key come from the configuration, as the server's settings file hands them over.
/// </summary>
[TestFixture]
[NonParallelizable]
public class SpeechModelConsentApiTests
{
    private const string AdminKey = "speech-admin-key-marker-91ae";
    private const string StatusPath = "/api/speech/status";
    private const string InstallPath = "/api/speech/models/install";
    private const string TranscribePath = "/api/speech/transcribe?language=de";
    private const string MissingModels = "missingModels";
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);

    private readonly List<string> _installed = [];
    private RecordingLoopbackServer _speech = null!;
    private AuditusApiFactory _factory = null!;
    private HttpClient _client = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _installed.Clear();
        _speech = await RecordingLoopbackServer.StartAsync(Answer);
    }

    [TearDown]
    public async Task TearDown()
    {
        _client?.Dispose();
        _factory?.Dispose();
        await _speech.DisposeAsync();
        await TestDatabase.RemoveOwnerAsync();
    }

    [Test]
    public async Task A_missing_model_is_installed_only_after_the_owner_asks_for_it()
    {
        await StartAsync();
        await WaitForAsync(SpeechModelInstallState.NotInstalled);

        using var recording = new ByteArrayContent(TestWav.Pcm16Mono());
        recording.Headers.ContentType = new MediaTypeHeaderValue(SpeechRules.WavMediaType);
        var heard = await _client.PostAsync(TranscribePath, recording);

        heard.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await heard.Content.ReadAsStringAsync()).ShouldContain(nameof(SpeechFailureKind.ModelsNotInstalled));
        Installations().ShouldBeEmpty();

        var body = await _client.GetStringAsync(StatusPath);
        body.ShouldNotContain(AdminKey);
        using var status = JsonDocument.Parse(body);
        var missing = status.RootElement.GetProperty(MissingModels).EnumerateArray().ToList();
        var ids = missing.Select(model => model.GetProperty("id").GetString()!).ToList();
        ids.ShouldBe([SpeechModelIds.Recognition, SpeechModelIds.Voice]);
        missing.ShouldAllBe(model => model.GetProperty("sizeBytes").GetInt64() > 0 && model.GetProperty("source").GetString()!.Length > 0);

        (await _client.PostAsJsonAsync(InstallPath, new { modelIds = ids })).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        await WaitForAsync(SpeechModelInstallState.Ready);

        Installations().Select(request => request.PathAndQuery).ShouldBe(ids.Select(id => "/v1/models/" + id));
        Installations().ShouldAllBe(request => request.Authorization == "Bearer " + AdminKey);
        using var after = JsonDocument.Parse(await _client.GetStringAsync(StatusPath));
        after.RootElement.TryGetProperty(MissingModels, out _).ShouldBeFalse();
    }

    [Test]
    public async Task With_the_models_already_there_nothing_is_reported_missing_and_nothing_is_installed()
    {
        _installed.AddRange([SpeechModelIds.Recognition, SpeechModelIds.Voice]);
        await StartAsync();
        await WaitForAsync(SpeechModelInstallState.Ready);

        using var status = JsonDocument.Parse(await _client.GetStringAsync(StatusPath));

        status.RootElement.TryGetProperty(MissingModels, out _).ShouldBeFalse();
        Installations().ShouldBeEmpty();
    }

    private async Task StartAsync()
    {
        _factory = new AuditusApiFactory(
            overrides: services =>
            {
                services.RemoveAll<SpeechModelInstallStatus>();
                services.AddSingleton<SpeechModelInstallStatus>();
                services.AddHostedService<SpeechModelInstallService>();
            },
            speechServiceUrl: _speech.Address,
            settings: new Dictionary<string, string?> { ["Auditus:Speech:ApiKey"] = AdminKey },
            realSpeechClient: true);
        _client = await _factory.CreateSignedInClientAsync();
    }

    private List<RecordedHttpRequest> Installations() => _speech.Received.Where(request => request.Method == HttpMethods.Post
        && request.PathAndQuery.StartsWith("/v1/models/", StringComparison.Ordinal)).ToList();

    private async Task WaitForAsync(SpeechModelInstallState state)
    {
        var status = _factory.Services.GetRequiredService<SpeechModelInstallStatus>();
        var until = DateTime.UtcNow + Patience;
        while (status.Current != state && DateTime.UtcNow < until)
        {
            await Task.Delay(50);
        }

        status.Current.ShouldBe(state);
    }

    // The list and the installation of Klacks.Stt; a recording without a model is refused as it is there.
    private Task Answer(RecordedHttpRequest request, HttpResponse response)
    {
        if (request.Method == HttpMethods.Get && request.PathAndQuery == "/v1/models")
        {
            return response.WriteAsJsonAsync(new { data = _installed.Select(id => new { id }).ToArray() });
        }

        if (request.Method == HttpMethods.Post && request.PathAndQuery.StartsWith("/v1/models/", StringComparison.Ordinal))
        {
            _installed.Add(request.PathAndQuery["/v1/models/".Length..]);
            response.StatusCode = StatusCodes.Status201Created;
        }
        else if (request.Method == HttpMethods.Post)
        {
            response.StatusCode = StatusCodes.Status404NotFound;
        }

        return Task.CompletedTask;
    }
}
