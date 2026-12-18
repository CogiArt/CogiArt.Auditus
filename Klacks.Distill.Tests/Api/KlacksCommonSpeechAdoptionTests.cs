// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Klacks.Common.Api.Core;
using Klacks.Common.Api.Core.Usage;
using Klacks.Common.Api.Preferences;
using Klacks.Common.Api.Speech;
using Klacks.Common.Api.Speech.Cloud;
using Klacks.Common.Api.Speech.Correction;
using Klacks.Common.Api.Speech.Glossary;
using Klacks.Common.Api.Speech.Synthesis;
using Klacks.Distill.Api.Application.Assistant;
using Klacks.Distill.Api.Application.Assistant.SpeechCorrection;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Preferences;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Infrastructure.Llm;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Api.Presentation.Hosting;
using Klacks.Distill.Api.Presentation.Security;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// Slice 2 of the Klacks.Common adoption (the speech area through the library). Rows the previous release wrote into
/// <c>speech_setting</c> and <c>speech_glossary_entry</c> are read by the library unchanged and changed in the same columns. Every port
/// the library leaves to the application resolves on the composed host to Distill's implementation, once: above all the correction
/// model, which pseudonymises the text before it leaves for a cloud model, and the cloud providers, which go through Distill's guarded
/// client. The library receives the speech addresses only after Distill's own rules: no remote cleanup, no speech service the endpoint
/// rule refuses (Distill's start check stops the start before anything is sent). A host configured like an instance of the company
/// server (the speech service on the internal container host with a key, the cleanup on a single-label host or a private address)
/// starts, and the library gets these addresses unchanged.
/// </summary>
[TestFixture]
public class KlacksCommonSpeechAdoptionTests
{
    private const string SettingsPath = "/api/speech/settings";
    private const string GlossaryPath = "/api/speech/glossary";
    private const string StoredVoice = "supertonic:M3";
    private const string StoredModel = "ribbon-1-int8";
    private const string ChangedVoice = "supertonic:F2";
    private const string Term = "Gasparoli";
    private const string Mishearing = "Gaspar Oli";
    private const string RemoteAddress = "https://speech.example.org/";
    private const string PlainRemoteAddress = "http://speech.example.org/";
    private const string LocalCleanupAddress = "http://127.0.0.1:8090/";
    private const string InternalHost = "distill-stt";
    private const string InternalAddress = "http://distill-stt:8000/";
    private const string ServerKey = "server-speech-key";

    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = new DistillApiFactory();
        _client = await _factory.CreateSignedInClientAsync();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Test]
    public async Task A_settings_row_the_previous_release_wrote_is_read_and_changed_in_the_same_columns()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await context.Database.ExecuteSqlRawAsync("DELETE FROM speech_setting");
            await context.Database.ExecuteSqlAsync(
                $"INSERT INTO speech_setting (id, engine, spoken_replies, reply_voice, ai_correction, cleanup, recognition_model, updated_utc) VALUES (1, 1, false, {StoredVoice}, true, false, {StoredModel}, now())");
        }

        var stored = await _client.GetFromJsonAsync<JsonElement>(SettingsPath);
        stored.GetProperty("engine").GetString().ShouldBe("LocalStt");
        stored.GetProperty("spokenReplies").GetBoolean().ShouldBeFalse();
        stored.GetProperty("replyVoice").GetString().ShouldBe(StoredVoice);
        stored.GetProperty("aiCorrection").GetBoolean().ShouldBeTrue();
        stored.GetProperty("cleanup").GetBoolean().ShouldBeFalse();
        stored.GetProperty("recognitionModel").GetString().ShouldBe(StoredModel);

        (await _client.PutAsJsonAsync(SettingsPath, new { engine = "LocalStt", replyVoice = ChangedVoice })).StatusCode
            .ShouldBe(HttpStatusCode.NoContent);

        await using var check = TestDatabase.CreateContext();
        (await check.Database.SqlQuery<string>($"SELECT reply_voice AS \"Value\" FROM speech_setting WHERE id = 1").SingleAsync())
            .ShouldBe(ChangedVoice);
        (await check.Database.SqlQuery<string>($"SELECT recognition_model AS \"Value\" FROM speech_setting WHERE id = 1").SingleAsync())
            .ShouldBe(StoredModel);
        (await check.Database.SqlQuery<bool>($"SELECT ai_correction AS \"Value\" FROM speech_setting WHERE id = 1").SingleAsync())
            .ShouldBeTrue();
    }

    [Test]
    public async Task A_glossary_row_the_previous_release_wrote_is_read_unchanged()
    {
        var id = Guid.NewGuid();
        await using (var context = TestDatabase.CreateContext())
        {
            await context.Database.ExecuteSqlRawAsync("DELETE FROM speech_glossary_entry");
            await context.Database.ExecuteSqlAsync(
                $"INSERT INTO speech_glossary_entry (id, term, mishearings, created_utc, updated_utc) VALUES ({id}, {Term}, {new[] { Mishearing }}, now(), now())");
        }

        var own = (await _client.GetFromJsonAsync<JsonElement>(GlossaryPath)).GetProperty("own").EnumerateArray().Single();

        own.GetProperty("id").GetGuid().ShouldBe(id);
        own.GetProperty("term").GetString().ShouldBe(Term);
        own.GetProperty("mishearings").EnumerateArray().Select(value => value.GetString()).ShouldBe([Mishearing]);
    }

    [Test]
    public void Every_port_the_library_leaves_to_the_application_resolves_to_distills_implementation_once()
    {
        using var scope = _factory.Services.CreateScope();
        var services = scope.ServiceProvider;

        ShouldBeDistills<ISpeechCorrectionModelResolver, DistillSpeechCorrectionModelResolver>(services);
        ShouldBeDistills<ICloudSpeechProviderSource, DistillCloudSpeechProviderSource>(services);
        ShouldBeDistills<ISpeechGlossaryNameSource, SpeechGlossaryNameSource>(services);
        ShouldBeDistills<ILlmUsageMeter, DistillLlmUsageMeter>(services);
        ShouldBeDistills<ISpokenTextFilter, DistillSpokenTextFilter>(services);
        ShouldBeDistills<ICurrentOwnerId, DistillOwnerId>(services);
        ShouldBeDistills<IUiLanguageChangedHook, NoteLanguageFollowsUiLanguage>(services);
        var speech = _factory.Services.GetRequiredService<IOptions<KlacksCommonOptions>>().Value.Speech;
        speech.RequireAppCorrectionResolver.ShouldBeTrue();
        speech.RequireAppCloudSpeechProviderSource.ShouldBeTrue();
    }

    [Test]
    public void A_remote_cleanup_address_never_reaches_the_library_and_a_local_one_does()
    {
        Handed(new() { [nameof(SpeechServiceOptions.CleanupUrl)] = RemoteAddress }).CleanupUrl.ShouldBeNull();
        Handed(new() { [nameof(SpeechServiceOptions.CleanupUrl)] = LocalCleanupAddress }).CleanupUrl.ShouldBe(LocalCleanupAddress);
    }

    [Test]
    public void A_speech_service_over_plain_http_fails_the_start_validation_and_https_reaches_the_library_unchanged()
    {
        Should.Throw<OptionsValidationException>(() =>
            Handed(new() { [nameof(SpeechServiceOptions.LocalSttUrl)] = PlainRemoteAddress, [nameof(SpeechServiceOptions.ApiKey)] = "k" }));
        Handed(new() { [nameof(SpeechServiceOptions.LocalSttUrl)] = RemoteAddress, [nameof(SpeechServiceOptions.ApiKey)] = "k" })
            .LocalSttUrl.ShouldBe(RemoteAddress);
    }

    [TestCase("http://distill-cleanup:8090/")]
    [TestCase("http://192.168.1.30:8090/")]
    public void A_host_with_the_company_server_shape_starts_and_hands_the_library_its_addresses(string cleanupAddress)
    {
        using var factory = new DistillApiFactory(
            speechServiceUrl: InternalAddress,
            settings: new Dictionary<string, string?>
            {
                [$"{SpeechServiceOptions.SectionName}:{nameof(SpeechServiceOptions.InternalServiceHost)}"] = InternalHost,
                [$"{SpeechServiceOptions.SectionName}:{nameof(SpeechServiceOptions.ApiKey)}"] = ServerKey,
                [$"{SpeechServiceOptions.SectionName}:{nameof(SpeechServiceOptions.CleanupUrl)}"] = cleanupAddress,
            });

        var speech = factory.Services.GetRequiredService<IOptions<KlacksCommonOptions>>().Value.Speech;

        speech.LocalSttUrl.ShouldBe(InternalAddress);
        speech.InternalServiceHost.ShouldBe(InternalHost);
        speech.HasApiKey.ShouldBeTrue();
        speech.CleanupUrl.ShouldBe(cleanupAddress);
    }

    private static void ShouldBeDistills<TPort, TDistill>(IServiceProvider services)
        where TPort : notnull
    {
        services.GetRequiredService<TPort>().ShouldBeOfType<TDistill>();
        services.GetServices<TPort>().Count().ShouldBe(1);
    }

    private static KcSpeechOptions Handed(Dictionary<string, string?> speech)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(speech.ToDictionary(
                entry => $"{SpeechServiceOptions.SectionName}:{entry.Key}", entry => entry.Value))
            .Build();
        using var provider = new ServiceCollection().AddDistillKlacksCommon(configuration).BuildServiceProvider();
        return provider.GetRequiredService<IOptions<KlacksCommonOptions>>().Value.Speech;
    }
}
