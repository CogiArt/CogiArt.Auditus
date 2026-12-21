// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Infrastructure.Mediator;
using CogiArt.Auditus.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The owner's colour theme and UI language on the server (owner decision 2026-12-13): both are null until stored, each write changes
/// only its own value, a value outside the lists of the web UI is a 400 with nothing stored, and a stored UI language makes the note
/// language follow it unless the owner chose a note language himself, exactly like the former report of the UI language.
/// </summary>
[TestFixture]
public class PreferencesApiTests
{
    private const string PreferencesPath = "/api/preferences";
    private const string ThemePath = "/api/preferences/theme";
    private const string LanguagePath = "/api/preferences/language";
    private const string SettingsPath = "/api/settings";
    private const string ThemeProperty = "theme";
    private const string LanguageProperty = "language";
    private const string NoteLanguageProperty = "noteLanguage";
    private const string ErrorsProperty = "errors";
    private const string ThemeKey = "Theme";
    private const string LanguageKey = "Language";
    private const string Dark = "dark";
    private const string HighContrast = "high-contrast";
    private const string German = "de";
    private const string French = "fr";
    private const string Italian = "it";
    private const int Budget = 12_345;

    private AuditusApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = new AuditusApiFactory();
        _client = await _factory.CreateSignedInClientAsync();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task Nothing_is_stored_before_the_first_write()
    {
        var preferences = await PreferencesAsync();

        preferences.GetProperty(ThemeProperty).ValueKind.ShouldBe(JsonValueKind.Null);
        preferences.GetProperty(LanguageProperty).ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task Each_write_changes_its_own_value_and_keeps_the_other()
    {
        (await PutThemeAsync(Dark)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await PutLanguageAsync(French)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await PutThemeAsync(HighContrast)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var preferences = await PreferencesAsync();
        preferences.GetProperty(ThemeProperty).GetString().ShouldBe(HighContrast);
        preferences.GetProperty(LanguageProperty).GetString().ShouldBe(French);
    }

    [Test]
    public async Task The_last_write_wins()
    {
        await PutLanguageAsync(French);
        await PutLanguageAsync(Italian);

        (await PreferencesAsync()).GetProperty(LanguageProperty).GetString().ShouldBe(Italian);
    }

    [TestCase("sepia")]
    [TestCase("Dark")]
    [TestCase("")]
    [TestCase("high-contrast-extra")]
    public async Task A_theme_outside_the_list_is_refused_and_nothing_is_stored(string theme)
    {
        await PutThemeAsync(Dark);

        var response = await PutThemeAsync(theme);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ErrorKeysAsync(response)).ShouldContain(ThemeKey);
        (await PreferencesAsync()).GetProperty(ThemeProperty).GetString().ShouldBe(Dark);
    }

    [TestCase("es")]
    [TestCase("DE")]
    [TestCase("")]
    [TestCase("de-CH")]
    public async Task A_language_outside_the_list_is_refused_and_neither_it_nor_the_note_language_is_stored(string language)
    {
        var response = await PutLanguageAsync(language);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ErrorKeysAsync(response)).ShouldContain(LanguageKey);
        (await PreferencesAsync()).GetProperty(LanguageProperty).ValueKind.ShouldBe(JsonValueKind.Null);
        (await NoteLanguageAsync()).ShouldNotBe(language);
    }

    [Test]
    public async Task A_missing_body_value_is_refused()
    {
        (await _client.PutAsJsonAsync(ThemePath, new { })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await _client.PutAsJsonAsync(LanguagePath, new { })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task The_note_language_follows_a_stored_ui_language()
    {
        await PutLanguageAsync(German);
        (await NoteLanguageAsync()).ShouldBe(German);

        await PutLanguageAsync(French);
        (await NoteLanguageAsync()).ShouldBe(French);
    }

    [Test]
    public async Task A_theme_write_does_not_touch_the_note_language()
    {
        await PutLanguageAsync(German);

        await PutThemeAsync(Dark);

        (await NoteLanguageAsync()).ShouldBe(German);
    }

    [Test]
    public async Task A_note_language_the_owner_chose_in_the_settings_stays()
    {
        await PutLanguageAsync(German);
        (await _client.PutAsJsonAsync(SettingsPath, new { noteLanguage = Italian, dailyTokenBudget = Budget })).EnsureSuccessStatusCode();

        (await PutLanguageAsync(French)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await NoteLanguageAsync()).ShouldBe(Italian);
        (await PreferencesAsync()).GetProperty(LanguageProperty).GetString().ShouldBe(French);
    }

    [Test]
    public async Task A_note_language_the_assistant_set_stays()
    {
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new SetNoteLanguageCommand(Italian), CancellationToken.None);
        }

        await PutLanguageAsync(German);

        (await NoteLanguageAsync()).ShouldBe(Italian);
    }

    [Test]
    public async Task Without_a_session_every_route_is_refused()
    {
        using var anonymous = _factory.CreateGuardedClient(allowAutoRedirect: false);

        (await anonymous.GetAsync(PreferencesPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.PutAsJsonAsync(ThemePath, new { theme = Dark })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.PutAsJsonAsync(LanguagePath, new { language = German })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    private Task<HttpResponseMessage> PutThemeAsync(string theme) => _client.PutAsJsonAsync(ThemePath, new { theme });

    private Task<HttpResponseMessage> PutLanguageAsync(string language) => _client.PutAsJsonAsync(LanguagePath, new { language });

    private async Task<JsonElement> PreferencesAsync() => await _client.GetFromJsonAsync<JsonElement>(PreferencesPath);

    private async Task<string?> NoteLanguageAsync() =>
        (await _client.GetFromJsonAsync<JsonElement>(SettingsPath)).GetProperty(NoteLanguageProperty).GetString();

    private static async Task<IReadOnlyList<string>> ErrorKeysAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty(ErrorsProperty).EnumerateObject().Select(error => error.Name).ToList();
}
