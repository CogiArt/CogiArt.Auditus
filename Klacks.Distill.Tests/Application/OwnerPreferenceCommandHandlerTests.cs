// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Tests.Integration;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The handlers of the owner's display preferences: a value outside the lists writes nothing, a stored UI language lets the note
/// language follow at the same moment, and the query answers nulls while nothing is stored.
/// </summary>
[TestFixture]
public class OwnerPreferenceCommandHandlerTests
{
    private static readonly DateTime Now = new(2026, 12, 13, 10, 0, 0, DateTimeKind.Utc);

    private IOwnerPreferenceRepository _preferences = null!;
    private IDistillSettingsRepository _settings = null!;
    private FixedClock _clock = null!;

    [SetUp]
    public void SetUp()
    {
        _preferences = Substitute.For<IOwnerPreferenceRepository>();
        _settings = Substitute.For<IDistillSettingsRepository>();
        _clock = new FixedClock(Now);
    }

    [TestCaseSource(typeof(UiThemes), nameof(UiThemes.All))]
    public async Task Every_theme_of_the_web_ui_is_stored(string theme)
    {
        var stored = await new UpdateOwnerThemeCommandHandler(_preferences, _clock)
            .Handle(new UpdateOwnerThemeCommand(new OwnerThemeInput { Theme = theme }), CancellationToken.None);

        stored.ShouldBeTrue();
        await _preferences.Received(1).SaveThemeAsync(SingleRowIds.OwnerAccount, theme, Now, Arg.Any<CancellationToken>());
    }

    [TestCase(null)]
    [TestCase("sepia")]
    [TestCase("LIGHT")]
    public async Task A_theme_outside_the_list_writes_nothing(string? theme)
    {
        var stored = await new UpdateOwnerThemeCommandHandler(_preferences, _clock)
            .Handle(new UpdateOwnerThemeCommand(new OwnerThemeInput { Theme = theme }), CancellationToken.None);

        stored.ShouldBeFalse();
        await _preferences.DidNotReceiveWithAnyArgs().SaveThemeAsync(default, default!, default, default);
    }

    [TestCaseSource(typeof(UiLanguages), nameof(UiLanguages.All))]
    public async Task A_stored_ui_language_lets_the_note_language_follow_at_the_same_moment(string language)
    {
        var stored = await LanguageHandler().Handle(new UpdateOwnerUiLanguageCommand(new OwnerUiLanguageInput { Language = language }), CancellationToken.None);

        stored.ShouldBeTrue();
        Received.InOrder(() =>
        {
            _preferences.SaveUiLanguageAsync(SingleRowIds.OwnerAccount, language, Now, Arg.Any<CancellationToken>());
            _settings.FollowUiLanguageAsync(language, Now, Arg.Any<CancellationToken>());
        });
    }

    [TestCase(null)]
    [TestCase("es")]
    [TestCase("de-CH")]
    public async Task A_language_outside_the_list_writes_neither_it_nor_the_note_language(string? language)
    {
        var stored = await LanguageHandler().Handle(new UpdateOwnerUiLanguageCommand(new OwnerUiLanguageInput { Language = language }), CancellationToken.None);

        stored.ShouldBeFalse();
        await _preferences.DidNotReceiveWithAnyArgs().SaveUiLanguageAsync(default, default!, default, default);
        await _settings.DidNotReceiveWithAnyArgs().FollowUiLanguageAsync(default!, default, default);
    }

    [Test]
    public async Task The_query_answers_nulls_while_nothing_is_stored_and_the_stored_values_afterwards()
    {
        var handler = new GetOwnerPreferencesQueryHandler(_preferences);
        (await handler.Handle(new GetOwnerPreferencesQuery(), CancellationToken.None)).ShouldBe(new OwnerPreferencesSummary(null, null));

        _preferences.FindAsync(SingleRowIds.OwnerAccount, Arg.Any<CancellationToken>())
            .Returns(new OwnerPreference { OwnerId = SingleRowIds.OwnerAccount, Theme = UiThemes.Dimmed, UiLanguage = UiLanguages.It });

        (await handler.Handle(new GetOwnerPreferencesQuery(), CancellationToken.None))
            .ShouldBe(new OwnerPreferencesSummary(UiThemes.Dimmed, UiLanguages.It));
    }

    private UpdateOwnerUiLanguageCommandHandler LanguageHandler() => new(_preferences, _settings, _clock);
}
