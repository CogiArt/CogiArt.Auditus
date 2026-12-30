// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text;
using System.Text.Json;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Models.Assistant;
using CogiArt.Auditus.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The entries of saved settings in the action log: the last entry of a value names what is stored, also when two changes run at the
/// same time, and a change and its entry are stored together or not at all.
/// </summary>
[TestFixture]
[NonParallelizable]
public class SettingsChangeLogApiTests
{
    private const string PollingPath = "/api/settings/polling";
    private const string BriefingPath = "/api/settings/briefing";
    private const string LanguagePath = "/api/owner-notifications/language";
    private const string NotificationPath = "/api/owner-notifications/settings";
    private const string ActionsPath = "/api/assistant/actions";
    private const string RefusalName = "auditus_test_refuse_log";
    private const string ReadingOn = """{"autoPollingEnabled":true,"pollIntervalMinutes":30}""";
    private const string ReadingOff = """{"autoPollingEnabled":false,"pollIntervalMinutes":30}""";

    private AuditusApiFactory _factory = null!;
    private HttpClient _client = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.EndSessionsAsync();
        await TestDatabase.RemoveOwnerAsync();
        _factory = new AuditusApiFactory();
        _client = _factory.CreateGuardedClient();
        _client.DefaultRequestHeaders.Add(HeaderNames.Origin, _client.BaseAddress!.GetLeftPart(UriPartial.Authority));
        await AuditusApiFactory.SignInAsync(_client);
    }

    [TearDown]
    public async Task TearDown()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await context.Database.ExecuteSqlRawAsync(
                $"DROP TRIGGER IF EXISTS {RefusalName} ON assistant_action_log; DROP FUNCTION IF EXISTS {RefusalName}();");
        }

        _client.Dispose();
        await _factory.DisposeAsync();
        await TestDatabase.RemoveOwnerAsync();
    }

    [Test]
    public async Task Two_saves_of_the_automatic_reading_at_once_leave_the_stored_value_as_the_last_entry()
    {
        await Save(PollingPath, ReadingOn);

        var written = await AtOnceAsync(LockPollingAsync, () => _client.PutAsync(PollingPath, Json(ReadingOff)),
            () => _client.PutAsync(PollingPath, Json(ReadingOn)));

        ShouldTellTheStory(written, "true", "false", "true");
    }

    [Test]
    public async Task Two_saves_of_the_briefing_at_once_leave_the_stored_value_as_the_last_entry()
    {
        await Save(BriefingPath, """{"sentenceEnabled":true,"pauseHours":4}""");

        var written = await AtOnceAsync(LockPollingAsync,
            () => _client.PutAsync(BriefingPath, Json("""{"sentenceEnabled":true,"pauseHours":8}""")),
            () => _client.PutAsync(BriefingPath, Json("""{"sentenceEnabled":true,"pauseHours":4}""")));

        ShouldTellTheStory(written, "4", "8", "4");
    }

    [Test]
    public async Task Two_saves_of_the_language_at_once_leave_the_stored_value_as_the_last_entry()
    {
        await Save(LanguagePath, """{"language":"de"}""");

        var written = await AtOnceAsync(LockNotificationsAsync,
            () => _client.PutAsync(LanguagePath, Json("""{"language":"fr"}""")),
            () => _client.PutAsync(LanguagePath, Json("""{"language":"de"}""")));

        ShouldTellTheStory(written, "de", "fr", "de");
    }

    [Test]
    public async Task A_yes_to_a_card_and_a_save_at_once_leave_the_stored_value_as_the_last_entry()
    {
        await Save(PollingPath, ReadingOn);
        var card = Open(AssistantActionKind.AutomaticReading, "true", "false");

        var written = await AtOnceAsync(LockPollingAsync, () => _client.PostAsync($"{ActionsPath}/{card.Id}/confirm", null),
            () => _client.PutAsync(PollingPath, Json(ReadingOn)));

        ShouldTellTheStory(written, "true", "false", "true");
    }

    [Test]
    public async Task An_undo_and_a_save_at_once_leave_the_stored_value_as_the_last_entry()
    {
        await Save(PollingPath, ReadingOn);
        var card = Open(AssistantActionKind.AutomaticReading, "true", "false");
        var confirmed = await _client.PostAsync($"{ActionsPath}/{card.Id}/confirm", null);
        var logId = JsonDocument.Parse(await confirmed.Content.ReadAsStringAsync()).RootElement.GetProperty("logId").GetGuid();

        var written = await AtOnceAsync(LockPollingAsync, () => _client.PostAsync($"{ActionsPath}/log/{logId}/undo", null),
            () => _client.PutAsync(PollingPath, Json(ReadingOff)));

        ShouldTellTheStory(written, "false", "true", "false");
    }

    [Test]
    public async Task A_save_and_a_yes_to_a_card_at_once_let_the_yes_see_the_saved_value()
    {
        await Save(PollingPath, ReadingOn);
        var card = Open(AssistantActionKind.AutomaticReading, "true", "false");

        var written = await AtOnceAsync(LockPollingAsync, () => _client.PutAsync(PollingPath, Json(ReadingOff)),
            () => _client.PostAsync($"{ActionsPath}/{card.Id}/confirm", null));

        ShouldTellTheStory(written, "true", "false", "false");
        written.OrderBy(entry => entry.CreatedUtc).Select(entry => $"{entry.Origin} {entry.Outcome}")
            .ShouldBe(["SettingsPage Executed", "ConfirmIcon NothingToChange"]);
    }

    [Test]
    public async Task A_save_and_an_undo_at_once_leave_the_saved_value_and_undo_nothing()
    {
        await Save(PollingPath, ReadingOn);
        var card = Open(AssistantActionKind.AutomaticReading, "true", "false");
        var confirmed = await _client.PostAsync($"{ActionsPath}/{card.Id}/confirm", null);
        var logId = JsonDocument.Parse(await confirmed.Content.ReadAsStringAsync()).RootElement.GetProperty("logId").GetGuid();

        var (saved, undone, written) = await BothAtOnceAsync(LockPollingAsync, () => _client.PutAsync(PollingPath, Json(ReadingOn)),
            () => _client.PostAsync($"{ActionsPath}/log/{logId}/undo", null));

        saved.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        undone.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await undone.Content.ReadAsStringAsync()).ShouldContain("ChangedMeanwhile");
        written.Select(entry => $"{entry.Origin} {entry.BeforeValue} {entry.AfterValue}").ShouldBe(["SettingsPage false true"]);
        (await StoredAsync(PollingPath)).ShouldContain("\"autoPollingEnabled\":true");
    }

    [Test]
    public async Task Two_values_changed_in_one_save_give_two_entries()
    {
        await Save(PollingPath, ReadingOn);
        var earlier = await EntriesAsync();

        await Save(PollingPath, """{"autoPollingEnabled":false,"pollIntervalMinutes":60}""");

        (await EntriesSinceAsync(earlier)).Select(entry => $"{entry.Kind} {entry.BeforeValue} {entry.AfterValue}")
            .ShouldBe(["AutomaticReading true false", "ReadingInterval 30 60"], ignoreOrder: true);
    }

    [TestCase(PollingPath, ReadingOn, ReadingOff)]
    [TestCase(BriefingPath, """{"sentenceEnabled":true,"pauseHours":4}""", """{"sentenceEnabled":false,"pauseHours":4}""")]
    [TestCase(LanguagePath, """{"language":"de"}""", """{"language":"fr"}""")]
    public async Task A_save_whose_entry_cannot_be_written_stores_nothing(string path, string before, string after)
    {
        await Save(path, before);
        var stored = await StoredAsync(path);
        await using (var context = TestDatabase.CreateContext())
        {
            await context.Database.ExecuteSqlRawAsync(
                $"CREATE OR REPLACE FUNCTION {RefusalName}() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN " +
                "RAISE EXCEPTION 'log refused by the test'; END $$; " +
                $"CREATE TRIGGER {RefusalName} BEFORE INSERT ON assistant_action_log FOR EACH ROW EXECUTE FUNCTION {RefusalName}();");
        }

        var response = await _client.PutAsync(path, Json(after));

        response.IsSuccessStatusCode.ShouldBeFalse();
        (await StoredAsync(path)).ShouldBe(stored);
    }

    private static async Task<List<AssistantActionLogEntry>> AtOnceAsync(
        Func<CogiArt.Auditus.Api.Infrastructure.Persistence.AuditusDbContext, Task> hold,
        Func<Task<HttpResponseMessage>> first,
        Func<Task<HttpResponseMessage>> second)
    {
        var (one, two, written) = await BothAtOnceAsync(hold, first, second);
        one.IsSuccessStatusCode.ShouldBeTrue();
        two.IsSuccessStatusCode.ShouldBeTrue();
        return written;
    }

    /// <summary>
    /// Holds the row both requests write, starts the first and then the second once the one before waits, and lets go: both are inside
    /// their write at the same time, so a value read without waiting for the other one would be the old one.
    /// </summary>
    private static async Task<(HttpResponseMessage First, HttpResponseMessage Second, List<AssistantActionLogEntry> Written)> BothAtOnceAsync(
        Func<CogiArt.Auditus.Api.Infrastructure.Persistence.AuditusDbContext, Task> hold,
        Func<Task<HttpResponseMessage>> first,
        Func<Task<HttpResponseMessage>> second)
    {
        var earlier = await EntriesAsync();
        Task<HttpResponseMessage> one;
        Task<HttpResponseMessage> two;
        await using (var holder = TestDatabase.CreateContext())
        {
            await using var transaction = await holder.Database.BeginTransactionAsync();
            await hold(holder);
            one = first();
            await UntilWaitingAsync(1);
            two = second();
            await UntilWaitingAsync(2);
            await transaction.CommitAsync();
        }

        return (await one, await two, await EntriesSinceAsync(earlier));
    }

    private static void ShouldTellTheStory(List<AssistantActionLogEntry> written, string start, string changed, string stored) =>
        written.OrderBy(entry => entry.CreatedUtc).Select(entry => $"{entry.BeforeValue} {entry.AfterValue}")
            .ShouldBe([$"{start} {changed}", $"{changed} {stored}"]);

    private static Task LockPollingAsync(CogiArt.Auditus.Api.Infrastructure.Persistence.AuditusDbContext context) =>
        context.AuditusSettings.ExecuteUpdateAsync(setters => setters.SetProperty(row => row.UpdatedUtc, row => row.UpdatedUtc));

    private static Task LockNotificationsAsync(CogiArt.Auditus.Api.Infrastructure.Persistence.AuditusDbContext context) =>
        context.OwnerNotificationSettings.ExecuteUpdateAsync(setters => setters.SetProperty(row => row.UpdatedUtc, row => row.UpdatedUtc));

    private static async Task UntilWaitingAsync(int count)
    {
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (DateTime.UtcNow < deadline)
        {
            await using var context = TestDatabase.CreateContext();
            var waiting = await context.Database
                .SqlQueryRaw<int>(
                    "SELECT count(*)::int AS \"Value\" FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'")
                .SingleAsync();
            if (waiting >= count)
            {
                return;
            }

            await Task.Delay(50);
        }

        Assert.Fail($"Fewer than {count} requests were waiting.");
    }

    private PendingAssistantAction Open(AssistantActionKind kind, string before, string value)
    {
        var pending = new PendingAssistantAction(Guid.NewGuid(), kind, [], value, before, DateTime.UtcNow.AddMinutes(5));
        _factory.Services.GetRequiredService<IPendingAssistantActionStore>().Open(pending);
        return pending;
    }

    private async Task Save(string path, string body) =>
        (await _client.PutAsync(path, Json(body))).StatusCode.ShouldBe(HttpStatusCode.NoContent);

    private Task<string> StoredAsync(string path) => _client.GetStringAsync(path == LanguagePath ? NotificationPath : path);

    private static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");

    private static async Task<List<AssistantActionLogEntry>> EntriesAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.AssistantActionLog.AsNoTracking().ToListAsync();
    }

    private static async Task<List<AssistantActionLogEntry>> EntriesSinceAsync(List<AssistantActionLogEntry> earlier) =>
        (await EntriesAsync()).Where(entry => earlier.All(known => known.Id != entry.Id)).ToList();
}
