// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Preferences;
using NSubstitute;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// The hook the CogiArt.Common preferences area calls after it stored the owner's UI language hands the language and the time of the change
/// to the one conditional write that lets the note language follow, nothing else.
/// </summary>
[TestFixture]
public class NoteLanguageFollowsUiLanguageTests
{
    private const string French = "fr";
    private static readonly DateTime Changed = new(2026, 12, 18, 9, 30, 0, DateTimeKind.Utc);

    [Test]
    public async Task A_stored_ui_language_reaches_the_note_language_follow_with_its_time()
    {
        var settings = Substitute.For<IAuditusSettingsRepository>();
        using var cancellation = new CancellationTokenSource();

        await new NoteLanguageFollowsUiLanguage(settings).OnChangedAsync(French, Changed, cancellation.Token);

        await settings.Received(1).FollowUiLanguageAsync(French, Changed, cancellation.Token);
        settings.ReceivedCalls().Count().ShouldBe(1);
    }
}
