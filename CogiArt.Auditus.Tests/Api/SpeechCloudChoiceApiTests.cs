// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.Sections;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Speech.Cloud;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Auditus.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// What the CogiArt.Common pin of the cloud consent means for Auditus. The library binds an own cloud choice to the owner's consent
/// only in an app that keeps consents, which is an app that takes over shared sections. Auditus is a connected app for the sign-in
/// only: it has no store for shared sections and always has its own speech service, so no consent can be given (409) or withdrawn (404).
/// So a stored cloud choice stays on without a question, and without a stored choice the local engine applies and no cloud model is
/// taken by itself, also when a cloud provider is usable. The pause of the recording is stored in the new column of
/// <c>speech_setting</c>.
/// </summary>
[TestFixture]
public class SpeechCloudChoiceApiTests
{
    private const string SettingsPath = "/api/speech/settings";
    private const string StatusPath = "/api/speech/status";
    private const string ConsentPath = "/api/speech/settings/cloud-consent";
    private const string ProvidersPath = "/api/llm/providers";
    private const string CloudProviderId = "openai";
    private const string CloudBaseUrl = "https://cloud.example.org/v1/";
    private const string CloudKey = "cloud-stt-key-marker-d1f0";
    private const string CloudHost = "cloud.example.org";
    private const int PauseMs = 1500;

    private AuditusApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = AuditusApiFactory.StartOnKestrel();
        _client = await _factory.CreateSignedInClientAsync();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        (await _client.PostAsJsonAsync(ProvidersPath, new
        {
            providerId = CloudProviderId, providerName = CloudProviderId, apiKey = CloudKey, requiresApiKey = true,
            baseUrl = CloudBaseUrl, isEnabled = true, priority = 1,
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task With_nothing_stored_the_local_engine_applies_and_a_usable_cloud_provider_is_not_taken()
    {
        var settings = await GetAsync(SettingsPath);

        settings.GetProperty("usableCloudModels").EnumerateArray().Select(model => model.GetString()).ShouldContain(SpeechModelIds.CloudOpenAi);
        settings.GetProperty("engine").GetString().ShouldBe("LocalStt");
        settings.GetProperty("recognitionModel").GetString().ShouldBe(SpeechModelIds.Recognition);
        settings.GetProperty("localModelsAvailable").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task A_cloud_choice_stored_by_the_previous_release_stays_on_without_a_question()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await context.Database.ExecuteSqlAsync(
                $"INSERT INTO speech_setting (id, engine, spoken_replies, reply_voice, ai_correction, cleanup, recognition_model, updated_utc) VALUES (1, 1, false, NULL, false, false, {SpeechModelIds.CloudOpenAi}, now())");
        }

        var settings = await GetAsync(SettingsPath);
        var status = await GetAsync(StatusPath);

        settings.GetProperty("engine").GetString().ShouldBe("LocalStt");
        settings.GetProperty("recognitionModel").GetString().ShouldBe(SpeechModelIds.CloudOpenAi);
        settings.TryGetProperty("cloudQuestions", out _).ShouldBeFalse();
        settings.TryGetProperty("cloudModelHosts", out _).ShouldBeFalse();
        status.GetProperty("engine").GetString().ShouldBe("LocalStt");
        status.GetProperty("ready").GetBoolean().ShouldBeTrue();
        (status.TryGetProperty("cloudConsentNeeded", out var needed) && needed.GetBoolean()).ShouldBeFalse();
    }

    [Test]
    public async Task Choosing_a_cloud_model_needs_no_host_and_nothing_waits_for_a_consent()
    {
        var chosen = await _client.PutAsJsonAsync(SettingsPath, new { engine = "LocalStt", recognitionModel = SpeechModelIds.CloudOpenAi });
        var question = new { kind = "recognition", service = "OpenAI", host = CloudHost };
        var agreed = await _client.PostAsJsonAsync(ConsentPath, question);
        using var withdraw = new HttpRequestMessage(HttpMethod.Delete, ConsentPath) { Content = JsonContent.Create(question) };
        var withdrawn = await _client.SendAsync(withdraw);

        chosen.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        agreed.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        withdrawn.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task The_pause_of_the_recording_is_stored_and_a_request_without_it_keeps_it()
    {
        (await _client.PutAsJsonAsync(SettingsPath, new { engine = "LocalStt", pauseMs = PauseMs })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _client.PutAsJsonAsync(SettingsPath, new { engine = "LocalStt", aiCorrection = false })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await GetAsync(SettingsPath)).GetProperty("pauseMs").GetInt32().ShouldBe(PauseMs);
        (await GetAsync(StatusPath)).GetProperty("pauseMs").GetInt32().ShouldBe(PauseMs);
    }

    [Test]
    public void Auditus_is_a_connected_app_for_the_sign_in_only_and_keeps_no_consents_so_shared_sections_need_new_release_notes()
    {
        using var scope = _factory.Services.CreateScope();

        scope.ServiceProvider.GetService<IAppLinkSharedSectionStore>().ShouldBeNull();

        var options = _factory.Services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value;
        options.AppLink.SignInOnlyEnabled.ShouldBeTrue();
        options.Speech.LocalSttAvailable.ShouldBeTrue();
    }

    private async Task<JsonElement> GetAsync(string path) => JsonDocument.Parse(await _client.GetStringAsync(path)).RootElement.Clone();
}
