// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Tests.Integration;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.Sections;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Speech.Settings;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The voice chosen in the shared settings, end to end over the real link: the other app is played by the library's own source side of
/// this application with a speech section of its own, so every read is sealed and opened as between two installations.
/// </summary>
[TestFixture]
[NonParallelizable]
public class HouseVoiceApiTests
{
    private const string ReturnOrigin = "http://localhost:5090";
    private const string StatusPath = "/api/llm/shared";
    private const string OwnVoice = "supertonic:M3";
    private const string HouseVoiceId = "supertonic:F4";

    private readonly ConfigurableSpeechSection _house = new();
    private AuditusApiFactory _factory = null!;
    private HttpClient _client = null!;
    private bool _reachable;
    private string _keyRing = string.Empty;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _reachable = true;
        _house.Content = Speech(HouseVoiceId);
        _keyRing = Path.Combine(Path.GetTempPath(), $"auditus-house-voice-tests-{Guid.NewGuid():N}");
        AuditusApiFactory? factory = null;
        factory = new AuditusApiFactory(
            services =>
            {
                PeerAddressStartupFilter.AddFirst(services, IPAddress.Loopback);
                services.PostConfigure<CogiArtCommonOptions>(options => options.AppLink.ReturnOrigin = ReturnOrigin);
                var offered = services.Single(descriptor => descriptor.ServiceType == typeof(IAppLinkSectionSource)
                    && descriptor.ImplementationType?.Name == "SpeechSectionSource");
                services.Remove(offered);
                services.AddSingleton<IAppLinkSectionSource>(_house);
                foreach (var name in new[] { AppLinkHttpClientNames.Source, AppLinkHttpClientNames.SourceOfThisServer })
                {
                    services.AddHttpClient(name).ConfigurePrimaryHttpMessageHandler(
                        () => new SwitchableHandler(() => _reachable, factory!.Server.CreateHandler()));
                }
            },
            _keyRing,
            settings: new Dictionary<string, string?> { [WebHostDefaults.ServerUrlsKey] = "http://127.0.0.1:5080" });
        _factory = factory;
        _client = await _factory.CreateSignedInClientAsync();
        await SaveOwnVoiceAsync(OwnVoice);
    }

    [TearDown]
    public async Task TearDown()
    {
        _client.Dispose();
        _factory.Dispose();
        await TestDatabase.RemoveOwnerAsync();
        await TestDatabase.ResetAsync();
    }

    [Test]
    public async Task Without_a_link_the_own_voice_applies()
    {
        await RefreshAsync();

        (await AppliedVoiceAsync()).ShouldBe(OwnVoice);
        (await _client.GetStringAsync(StatusPath)).ShouldContain("\"voiceAtHouse\":false");
    }

    [Test]
    public async Task Once_linked_the_shared_voice_reads_and_the_own_voice_stays_stored()
    {
        await PairAsync();

        await RefreshAsync();

        (await AppliedVoiceAsync()).ShouldBe(HouseVoiceId);
        (await StoredVoiceAsync()).ShouldBe(OwnVoice);
        (await _client.GetStringAsync(StatusPath)).ShouldContain("\"voiceAtHouse\":true");
    }

    [Test]
    public async Task Without_a_stored_row_the_shared_voice_reads_with_the_defaults_and_stores_nothing()
    {
        await ExecuteAsync("DELETE FROM speech_setting");
        await PairAsync();

        await RefreshAsync();

        (await AppliedVoiceAsync()).ShouldBe(HouseVoiceId);
        await using var context = TestDatabase.CreateContext();
        (await context.Set<SpeechSetting>().CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task Saving_another_speech_setting_leaves_the_stored_voice()
    {
        await PairAsync();
        await RefreshAsync();

        var response = await _client.PutAsJsonAsync("/api/speech/settings", new { engine = "LocalStt", spokenReplies = false });

        response.IsSuccessStatusCode.ShouldBeTrue();
        (await StoredVoiceAsync()).ShouldBe(OwnVoice);
    }

    [Test]
    public async Task Another_voice_saved_while_the_shared_voice_applies_is_refused_and_nothing_is_stored()
    {
        await PairAsync();
        await RefreshAsync();

        var response = await _client.PutAsJsonAsync("/api/speech/settings", new { engine = "LocalStt", replyVoice = "supertonic:M1" });

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await response.Content.ReadAsStringAsync()).ShouldContain(SpeechErrorTexts.ManagedElsewhereTitle);
        (await StoredVoiceAsync()).ShouldBe(OwnVoice);
    }

    [Test]
    public async Task The_unchanged_voice_and_the_reply_switch_are_saved_while_the_shared_voice_applies()
    {
        await PairAsync();
        await RefreshAsync();

        var unchanged = await _client.PutAsJsonAsync("/api/speech/settings", new { engine = "LocalStt", replyVoice = OwnVoice });
        var replies = await _client.PutAsJsonAsync("/api/speech/voice/spoken-replies", new { spokenReplies = false });

        unchanged.IsSuccessStatusCode.ShouldBeTrue();
        replies.IsSuccessStatusCode.ShouldBeTrue();
        (await StoredVoiceAsync()).ShouldBe(OwnVoice);
    }

    [Test]
    public async Task Without_a_link_another_voice_is_saved()
    {
        var response = await _client.PutAsJsonAsync("/api/speech/settings", new { engine = "LocalStt", replyVoice = "supertonic:M1" });

        response.IsSuccessStatusCode.ShouldBeTrue();
        (await StoredVoiceAsync()).ShouldBe("supertonic:M1");
    }

    [Test]
    public async Task A_house_that_cannot_be_reached_leaves_the_last_value()
    {
        await PairAsync();
        await RefreshAsync();
        _reachable = false;

        (await RefreshAsync()).ShouldBeFalse();

        (await AppliedVoiceAsync()).ShouldBe(HouseVoiceId);
    }

    [Test]
    public async Task A_house_not_reached_yet_leaves_the_own_voice_and_is_asked_again_soon()
    {
        await PairAsync();
        _reachable = false;

        (await RefreshAsync()).ShouldBeTrue();

        (await AppliedVoiceAsync()).ShouldBe(OwnVoice);
    }

    [TestCase("supertonic:X9")]
    [TestCase(null)]
    public async Task An_answer_without_a_known_voice_leaves_the_last_value(string? voice)
    {
        await PairAsync();
        await RefreshAsync();
        _house.Content = voice is null ? "no json"u8.ToArray() : Speech(voice);

        await RefreshAsync();

        (await AppliedVoiceAsync()).ShouldBe(HouseVoiceId);
    }

    [Test]
    public async Task A_link_ended_at_the_house_brings_the_own_voice_back()
    {
        var linkId = await PairAsync();
        await RefreshAsync();
        (await _client.DeleteAsync($"/api/app-link/clients/{linkId}")).IsSuccessStatusCode.ShouldBeTrue();

        await RefreshAsync();

        (await AppliedVoiceAsync()).ShouldBe(OwnVoice);
    }

    [Test]
    public async Task A_link_row_that_is_gone_brings_the_own_voice_back_at_once()
    {
        await PairAsync();
        await RefreshAsync();
        await using (var context = TestDatabase.CreateContext())
        {
            (await context.Set<AppLinkSource>().ExecuteDeleteAsync()).ShouldBeGreaterThan(0);
        }

        (await AppliedVoiceAsync()).ShouldBe(OwnVoice);
    }

    [Test]
    public async Task A_withdrawn_right_on_the_speech_section_brings_the_own_voice_back()
    {
        await PairAsync();
        await RefreshAsync();
        await ExecuteAsync($"UPDATE app_link_client SET allowed_sections = replace(allowed_sections, '{AppLinkProtocol.SpeechSection}', 'x')");

        await RefreshAsync();

        (await AppliedVoiceAsync()).ShouldBe(OwnVoice);
        (await _client.GetStringAsync(StatusPath)).ShouldContain("\"voiceAtHouse\":false");
    }

    private static byte[] Speech(string voice) => Encoding.UTF8.GetBytes(
        $$"""{"engine":"Local","spokenReplies":true,"replyVoice":"{{voice}}","aiCorrection":true,"cleanup":true,"recognitionModel":"something-new"}""");

    private async Task<Guid> PairAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var (offered, created) = await scope.ServiceProvider.GetRequiredService<AppLinkSourceService>()
            .OfferPairingAsync("auditus", ReturnOrigin, CancellationToken.None);
        offered.ShouldBe(AppLinkPairingOfferOutcome.Created);
        (await scope.ServiceProvider.GetRequiredService<AppLinkPairingService>().PairAsync(created!.Code, CancellationToken.None))
            .ShouldBe(AppLinkPairingOutcome.Paired);
        return (await scope.ServiceProvider.GetRequiredService<IAppLinkLinkedStore>().ReadAsync(CancellationToken.None))!.LinkId;
    }

    private async Task<bool> RefreshAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IHouseVoice>().RefreshAsync(CancellationToken.None);
    }

    private async Task<string?> AppliedVoiceAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<ISpeechSettingsReader>().GetAsync(CancellationToken.None)).ReplyVoice;
    }

    private async Task SaveOwnVoiceAsync(string voice)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ISpeechSettingsRepository>()
            .SaveAsync(SpeechEngine.LocalStt, null, voice, null, null, null, DateTime.UtcNow, CancellationToken.None);
    }

    private static async Task<string?> StoredVoiceAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return (await context.Set<SpeechSetting>().AsNoTracking().SingleAsync()).ReplyVoice;
    }

    private static async Task ExecuteAsync(string sql)
    {
        await using var context = TestDatabase.CreateContext();
        (await context.Database.ExecuteSqlRawAsync(sql)).ShouldBeGreaterThan(0);
    }
}
