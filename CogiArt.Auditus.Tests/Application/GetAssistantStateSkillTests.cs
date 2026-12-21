// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Auditus.Api.Application.Assistant.Resources;
using CogiArt.Auditus.Api.Application.Assistant.Skills;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Domain.Enums;
using NSubstitute;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// get_assistant_state reports the note language, spoken replies and the voice: codes and a flag only, no external content.
/// </summary>
[TestFixture]
public class GetAssistantStateSkillTests
{
    [Test]
    public async Task Get_assistant_state_returns_codes_and_flags_only()
    {
        var settings = Substitute.For<IAuditusSettingsProvider>();
        settings.GetAsync(Arg.Any<CancellationToken>()).Returns(new EffectiveAuditusSettings("de", 1000, StartGreetingMode.Model));
        var speech = Substitute.For<ISpeechSettingsReader>();
        speech.GetAsync(Arg.Any<CancellationToken>()).Returns(new EffectiveSpeechSettings(SpeechEngine.LocalStt, false, "supertonic:M1"));

        var result = await new GetAssistantStateSkill(settings, speech).ExecuteAsync(new Dictionary<string, object?>(), CancellationToken.None);

        result.Success.ShouldBeTrue();
        result.ContainsExternalContent.ShouldBeFalse();
        result.Data.ShouldBe(new AssistantStateResult("de", false, "supertonic:M1"));
        typeof(AssistantStateResult).GetProperties().Select(property => property.Name)
            .ShouldBe([nameof(AssistantStateResult.NoteLanguage), nameof(AssistantStateResult.SpokenReplies), nameof(AssistantStateResult.ReplyVoice)]);
    }
}
