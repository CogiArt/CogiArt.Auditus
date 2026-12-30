// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Models.Assistant;
using CogiArt.Auditus.Api.Presentation.Hosting;
using CogiArt.Auditus.Tests.Integration;
using CogiArt.Common.Api.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The few settings a page of several apps (<c>Auditus:Hosting:FrameOrigins</c>) may change itself: the schedule of the automatic
/// reading, the briefing, the language of the notification messages, reading answers aloud and the cards for these. Each takes its
/// named values only and leaves the same records as on Auditus' own page.
/// </summary>
[TestFixture]
[NonParallelizable]
public class SharedPagePlainSettingsApiTests
{
    private const string FrameOrigin = "https://apps.example.org";
    private const string PollingPath = "/api/settings/polling";
    private const string BriefingPath = "/api/settings/briefing";
    private const string LanguagePath = "/api/owner-notifications/language";
    private const string NotificationPath = "/api/owner-notifications/settings";
    private const string GeneralPath = "/api/settings";
    private const string SpeechPath = "/api/speech/settings";
    private const string SpokenRepliesPath = "/api/speech/voice/spoken-replies";
    private const string ActionsPath = "/api/assistant/actions";

    private static readonly Dictionary<string, string?> Framed = new()
    {
        [AuditusHostingProfile.FrameOriginsKey + ":0"] = FrameOrigin,
    };

    private AuditusApiFactory _factory = null!;
    private HttpClient _client = null!;
    private string _ownOrigin = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.EndSessionsAsync();
        await TestDatabase.RemoveOwnerAsync();
        _factory = new AuditusApiFactory(settings: Framed);
        _client = _factory.CreateGuardedClient();
        _ownOrigin = _client.BaseAddress!.GetLeftPart(UriPartial.Authority);
        From(_ownOrigin);
        await AuditusApiFactory.SignInAsync(_client);
    }

    [TearDown]
    public async Task TearDown()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
        await TestDatabase.RemoveOwnerAsync();
    }

    [Test]
    public async Task The_shared_page_reads_the_action_log_with_its_kinds_and_origins_as_names()
    {
        await ShouldChange(_ownOrigin, PollingPath, """{"autoPollingEnabled":true,"pollIntervalMinutes":30}""");
        await ShouldChange(FrameOrigin, PollingPath, """{"autoPollingEnabled":false,"pollIntervalMinutes":30}""");

        var list = await _client.GetStringAsync("/api/assistant/actions");

        list.ShouldContain("\"kind\":\"AutomaticReading\"");
        list.ShouldContain("\"origin\":\"SettingsPage\"");
        list.ShouldContain("\"outcome\":\"Executed\"");
    }

    [Test]
    public async Task The_shared_page_changes_the_schedule_of_the_automatic_reading_with_its_two_values()
    {
        await ShouldChange(_ownOrigin, PollingPath, """{"autoPollingEnabled":true,"pollIntervalMinutes":30}""");
        var general = await ReadAsync(GeneralPath);

        await ShouldChange(FrameOrigin, PollingPath, """{"autoPollingEnabled":false,"pollIntervalMinutes":45}""");

        var polling = await JsonAsync(PollingPath);
        polling.GetProperty("autoPollingEnabled").GetBoolean().ShouldBeFalse();
        polling.GetProperty("pollIntervalMinutes").GetInt32().ShouldBe(45);
        (await ReadAsync(GeneralPath)).ShouldBe(general);
    }

    [Test]
    public async Task The_shared_page_changes_the_briefing_with_its_two_values()
    {
        await ShouldChange(_ownOrigin, BriefingPath, """{"sentenceEnabled":true,"pauseHours":12}""");
        var general = await ReadAsync(GeneralPath);

        await ShouldChange(FrameOrigin, BriefingPath, """{"sentenceEnabled":false,"pauseHours":6}""");

        var briefing = await JsonAsync(BriefingPath);
        briefing.GetProperty("sentenceEnabled").GetBoolean().ShouldBeFalse();
        briefing.GetProperty("pauseHours").GetInt32().ShouldBe(6);
        (await ReadAsync(GeneralPath)).ShouldBe(general);
    }

    [Test]
    public async Task The_shared_page_changes_the_language_of_the_messages_and_nothing_about_their_channel()
    {
        await ShouldChange(FrameOrigin, LanguagePath, """{"language":"fr"}""");

        var stored = await JsonAsync(NotificationPath);
        stored.GetProperty("language").GetString().ShouldBe("fr");
        stored.GetProperty("telegramEnabled").GetBoolean().ShouldBeFalse();
        stored.GetProperty("hasBotToken").GetBoolean().ShouldBeFalse();
        stored.GetProperty("paired").GetBoolean().ShouldBeFalse();
    }

    [TestCase(PollingPath, """{"autoPollingEnabled":false,"pollIntervalMinutes":45,"dailyTokenBudget":900000}""")]
    [TestCase(PollingPath, """{"autoPollingEnabled":false,"pollIntervalMinutes":45,"sentenceEnabled":false}""")]
    [TestCase(BriefingPath, """{"sentenceEnabled":false,"pauseHours":6,"dailyTokenBudget":900000}""")]
    [TestCase(BriefingPath, """{"sentenceEnabled":false,"pauseHours":6,"noteLanguage":"it"}""")]
    [TestCase(LanguagePath, """{"language":"fr","telegramEnabled":true}""")]
    [TestCase(LanguagePath, """{"language":"fr","botToken":"123456:not-a-real-token"}""")]
    public async Task A_further_value_is_refused_and_nothing_changes(string path, string body)
    {
        var before = await AllSettingsAsync();

        From(FrameOrigin);
        var response = await _client.PutAsync(path, Json(body));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await AllSettingsAsync()).ShouldBe(before);
    }

    [Test]
    public async Task Reading_aloud_is_switched_from_the_shared_page_and_the_voice_stays()
    {
        From(_ownOrigin);
        (await _client.PutAsync(SpeechPath, Json("""{"engine":"LocalStt","spokenReplies":false,"replyVoice":"supertonic:M3","aiCorrection":false}""")))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await ShouldChange(FrameOrigin, SpokenRepliesPath, """{"spokenReplies":true,"replyVoice":"supertonic:M4","engine":"None"}""");

        var speech = await JsonAsync(SpeechPath);
        speech.GetProperty("spokenReplies").GetBoolean().ShouldBeTrue();
        speech.GetProperty("replyVoice").GetString().ShouldBe("supertonic:M3");
        speech.GetProperty("engine").GetString().ShouldBe("LocalStt");
    }

    [Test]
    public async Task The_voice_is_not_chosen_from_the_shared_page()
    {
        From(_ownOrigin);
        (await _client.PutAsync(SpeechPath, Json("""{"engine":"LocalStt","replyVoice":"supertonic:M3","aiCorrection":false}""")))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        From(FrameOrigin);
        var response = await _client.PutAsync(SpeechPath, Json("""{"engine":"LocalStt","replyVoice":"supertonic:M4","aiCorrection":false}"""));

        ShouldNameTheOwnPage(response);
        (await JsonAsync(SpeechPath)).GetProperty("replyVoice").GetString().ShouldBe("supertonic:M3");
    }

    [TestCase(AssistantActionKind.AutomaticReading, "true", "false")]
    [TestCase(AssistantActionKind.ReadingInterval, "30", "60")]
    [TestCase(AssistantActionKind.SpokenReplies, "false", "true")]
    public async Task A_card_of_these_settings_is_confirmed_and_undone_on_both_pages_with_the_same_records(
        AssistantActionKind kind, string before, string value)
    {
        await ShouldChange(_ownOrigin, PollingPath, """{"autoPollingEnabled":true,"pollIntervalMinutes":30}""");
        await ShouldChange(_ownOrigin, SpokenRepliesPath, """{"spokenReplies":false}""");

        var presets = (await RecordsAsync()).Count;

        await ConfirmAndUndoAsync(_ownOrigin, kind, before, value);
        var onTheOwnPage = await RecordsAsync();
        await ConfirmAndUndoAsync(FrameOrigin, kind, before, value);

        var records = await RecordsAsync();
        (onTheOwnPage.Count - presets).ShouldBe(2);
        (records.Count - onTheOwnPage.Count).ShouldBe(2);
        records.Take(records.Count - onTheOwnPage.Count).ShouldBe(onTheOwnPage.Take(onTheOwnPage.Count - presets), ignoreOrder: true);
    }

    [TestCase(AssistantActionKind.DailyTokenLimit, "40000", "1000")]
    [TestCase(AssistantActionKind.NoteLanguage, "de", "fr")]
    [TestCase(AssistantActionKind.ReplyVoice, "supertonic:F1", "supertonic:M4")]
    public async Task A_card_of_another_setting_is_still_answered_on_the_own_page_only(
        AssistantActionKind kind, string before, string value)
    {
        var pending = Open(kind, before, value);

        From(FrameOrigin);
        var response = await _client.PostAsync($"{ActionsPath}/{pending.Id}/confirm", null);

        ShouldNameTheOwnPage(response);
        _factory.Services.GetRequiredService<IPendingAssistantActionStore>().Current()!.Id.ShouldBe(pending.Id);
        (await RecordsAsync()).ShouldBeEmpty();
    }

    [TestCase(PollingPath, """{"autoPollingEnabled":true,"pollIntervalMinutes":30}""",
        """{"autoPollingEnabled":true,"pollIntervalMinutes":60}""", AssistantActionKind.ReadingInterval, "30", "60")]
    [TestCase(PollingPath, """{"autoPollingEnabled":true,"pollIntervalMinutes":30}""",
        """{"autoPollingEnabled":false,"pollIntervalMinutes":30}""", AssistantActionKind.AutomaticReading, "true", "false")]
    [TestCase(BriefingPath, """{"sentenceEnabled":true,"pauseHours":4}""",
        """{"sentenceEnabled":true,"pauseHours":8}""", AssistantActionKind.BriefingPause, "4", "8")]
    [TestCase(BriefingPath, """{"sentenceEnabled":true,"pauseHours":4}""",
        """{"sentenceEnabled":false,"pauseHours":4}""", AssistantActionKind.BriefingSentence, "true", "false")]
    [TestCase(LanguagePath, """{"language":"de"}""", """{"language":"fr"}""", AssistantActionKind.NotificationLanguage, "de", "fr")]
    public async Task A_change_writes_one_entry_with_both_values_and_the_same_value_none(
        string path, string before, string after, AssistantActionKind kind, string oldValue, string newValue)
    {
        foreach (var origin in new[] { _ownOrigin, FrameOrigin })
        {
            await ShouldChange(origin, path, before);
            var earlier = await EntryIdsAsync();

            await ShouldChange(origin, path, after);

            var written = await EntriesSinceAsync(earlier);
            var entry = written.ShouldHaveSingleItem();
            entry.Kind.ShouldBe(kind);
            entry.Origin.ShouldBe(AssistantActionOrigin.SettingsPage);
            entry.Outcome.ShouldBe(AssistantActionOutcome.Executed);
            entry.BeforeValue.ShouldBe(oldValue);
            entry.AfterValue.ShouldBe(newValue);

            From(origin);
            var listed = (await JsonAsync(ActionsPath)).EnumerateArray().Single(item => item.GetProperty("id").GetGuid() == entry.Id);
            listed.GetProperty("canUndo").GetBoolean().ShouldBeFalse();
            var stored = await ReadAsync(path == LanguagePath ? NotificationPath : path);
            (await _client.PostAsync($"{ActionsPath}/log/{entry.Id}/undo", null)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
            (await ReadAsync(path == LanguagePath ? NotificationPath : path)).ShouldBe(stored);

            var withTheChange = await EntryIdsAsync();
            await ShouldChange(origin, path, after);
            (await EntriesSinceAsync(withTheChange)).ShouldBeEmpty(origin);
        }
    }

    [Test]
    public async Task A_row_of_a_kind_and_origin_this_version_does_not_know_is_listed_and_not_undone()
    {
        var row = new AssistantActionLogEntry
        {
            Id = Guid.NewGuid(),
            CreatedUtc = DateTime.UtcNow,
            Kind = (AssistantActionKind)99,
            Origin = (AssistantActionOrigin)99,
            Outcome = AssistantActionOutcome.Executed,
            BeforeValue = "1",
            AfterValue = "2",
        };
        await using (var context = TestDatabase.CreateContext())
        {
            context.AssistantActionLog.Add(row);
            await context.SaveChangesAsync();
        }

        var listed = (await JsonAsync(ActionsPath)).EnumerateArray().Single(item => item.GetProperty("id").GetGuid() == row.Id);
        listed.GetProperty("kind").GetInt32().ShouldBe(99);
        listed.GetProperty("origin").GetInt32().ShouldBe(99);
        (await _client.PostAsync($"{ActionsPath}/log/{row.Id}/undo", null)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    private PendingAssistantAction Open(AssistantActionKind kind, string before, string value)
    {
        var pending = new PendingAssistantAction(Guid.NewGuid(), kind, [], value, before, DateTime.UtcNow.AddMinutes(5));
        _factory.Services.GetRequiredService<IPendingAssistantActionStore>().Open(pending);
        return pending;
    }

    private async Task ConfirmAndUndoAsync(string origin, AssistantActionKind kind, string before, string value)
    {
        var pending = Open(kind, before, value);
        From(origin);
        var confirmed = await _client.PostAsync($"{ActionsPath}/{pending.Id}/confirm", null);
        confirmed.StatusCode.ShouldBe(HttpStatusCode.OK);
        var logId = JsonDocument.Parse(await confirmed.Content.ReadAsStringAsync()).RootElement.GetProperty("logId").GetGuid();
        var undone = await _client.PostAsync($"{ActionsPath}/log/{logId}/undo", null);
        undone.StatusCode.ShouldBe(HttpStatusCode.OK, origin);
    }

    private async Task<List<string>> RecordsAsync() =>
        (await JsonAsync(ActionsPath)).EnumerateArray()
            .Select(entry => string.Join(
                '|',
                new[] { "kind", "origin", "outcome", "beforeValue", "afterValue" }.Select(name => entry.GetProperty(name).ToString())))
            .ToList();

    private static async Task<List<Guid>> EntryIdsAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.AssistantActionLog.Select(entry => entry.Id).ToListAsync();
    }

    private static async Task<List<AssistantActionLogEntry>> EntriesSinceAsync(List<Guid> earlier)
    {
        await using var context = TestDatabase.CreateContext();
        return await context.AssistantActionLog.Where(entry => !earlier.Contains(entry.Id)).ToListAsync();
    }

    private async Task<string> AllSettingsAsync() => string.Join(
        '\n',
        await ReadAsync(GeneralPath), await ReadAsync(PollingPath), await ReadAsync(BriefingPath), await ReadAsync(NotificationPath));

    private Task<string> ReadAsync(string path) => _client.GetStringAsync(path);

    private async Task<JsonElement> JsonAsync(string path) => JsonDocument.Parse(await ReadAsync(path)).RootElement;

    private async Task ShouldChange(string origin, string path, string body)
    {
        From(origin);
        (await _client.PutAsync(path, Json(body))).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");

    private static void ShouldNameTheOwnPage(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        response.Headers.GetValues(KcFreshSignIn.HeaderName).ShouldBe([KcFreshSignIn.OwnPageValue]);
    }

    private void From(string origin)
    {
        _client.DefaultRequestHeaders.Remove(HeaderNames.Origin);
        _client.DefaultRequestHeaders.Add(HeaderNames.Origin, origin);
    }
}
