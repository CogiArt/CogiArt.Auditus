// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using CogiArt.Auditus.Api.Application.Assistant;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Domain.Models.Assistant;
using CogiArt.Auditus.Api.Domain.Services.Assistant.Providers;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// The request of one round: the fixed system prompt, a volatile part with the date and the local time only, the given history and last message, the
/// skills offered, the output limit and the usage hook, and nothing that could carry foreign text or an image.
/// </summary>
[TestFixture]
public class AssistantPromptBuilderTests
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 1, 12, 5, 0, TimeSpan.FromHours(1));

    private static readonly string TimeLine = "Today's date: 2026-12-01." + string.Format(
        CultureInfo.InvariantCulture, AssistantSystemPrompt.LocalTimeFormat, "12:05", "+01:00");

    [Test]
    public void Only_a_zone_without_offset_asks_for_the_label_UTC()
    {
        var utc = AssistantPromptBuilder.Build("m", Noon.ToOffset(TimeSpan.Zero), [], "now", [], _ => { });
        var ahead = AssistantPromptBuilder.Build("m", Noon, [], "now", [], _ => { });

        utc.VolatileSystemPrompt!.ShouldContain("local time is 11:05 (UTC+00:00)");
        utc.VolatileSystemPrompt!.ShouldEndWith(AssistantSystemPrompt.UtcZoneNote);
        ahead.VolatileSystemPrompt!.ShouldNotContain(AssistantSystemPrompt.UtcZoneNote);
    }

    [Test]
    public void The_request_carries_the_fixed_prompt_the_date_and_the_given_messages()
    {
        var function = new LLMFunction { Name = "list_notes" };
        LLMUsage? seen = null;

        var request = AssistantPromptBuilder.Build(
            "m1", Noon, [new LLMMessage { Role = "user", Content = "earlier" }], "now", [function], usage => seen = usage);
        request.OnStreamUsage!(new LLMUsage { InputTokens = 3 });

        request.ModelId.ShouldBe("m1");
        request.SystemPrompt.ShouldBe(AssistantSystemPrompt.Text);
        request.VolatileSystemPrompt.ShouldBe(TimeLine);
        request.Message.ShouldBe("now");
        request.ConversationHistory.Single().Content.ShouldBe("earlier");
        request.AvailableFunctions.ShouldBe([function]);
        request.MaxTokens.ShouldBe(AssistantDefaults.MaxOutputTokens);
        request.Stream.ShouldBeTrue();
        request.StopSequences.ShouldBeNull();
        request.ToolChoice.ShouldBeNull();
        request.ImagePng.ShouldBeNull();
        seen!.InputTokens.ShouldBe(3);
    }

    [Test]
    public void The_character_count_adds_prompt_messages_and_skill_descriptions()
    {
        var request = AssistantPromptBuilder.Build("m", Noon, [new LLMMessage { Content = "abc" }], "de", [], _ => { });

        AssistantPromptBuilder.CountChars(request, 10).ShouldBe(
            AssistantSystemPrompt.Text.Length + request.VolatileSystemPrompt!.Length + 3 + 2 + 10);
    }

    [Test]
    public void A_turn_context_is_appended_to_the_volatile_prompt_only()
    {
        var plain = AssistantPromptBuilder.Build("m", Noon, [], "now", [], _ => { });
        var withContext = AssistantPromptBuilder.Build("m", Noon, [], "now", [], _ => { }, "BRIEF");

        plain.VolatileSystemPrompt.ShouldBe(TimeLine);
        withContext.VolatileSystemPrompt.ShouldBe(TimeLine + AssistantSystemPrompt.TurnContextSeparator + "BRIEF");
        withContext.SystemPrompt.ShouldBe(AssistantSystemPrompt.Text);
        AssistantPromptBuilder.CountChars(withContext, 0).ShouldBe(
            AssistantPromptBuilder.CountChars(plain, 0) + AssistantSystemPrompt.TurnContextSeparator.Length + "BRIEF".Length);
    }
}
