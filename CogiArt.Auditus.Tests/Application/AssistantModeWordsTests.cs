// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Tests.Architecture;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// The words for the two modes the system prompt gives the model are the words the UI shows in each of its languages.
/// </summary>
[TestFixture]
public class AssistantModeWordsTests
{
    private const string AiSummaryKey = "processing-mode.distill";
    private const string NotifyOnlyKey = "processing-mode.notify-only";

    [TestCase("de", AssistantSystemPrompt.AiSummaryWordGerman, AssistantSystemPrompt.NotifyOnlyWordGerman)]
    [TestCase("fr", AssistantSystemPrompt.AiSummaryWordFrench, AssistantSystemPrompt.NotifyOnlyWordFrench)]
    [TestCase("it", AssistantSystemPrompt.AiSummaryWordItalian, AssistantSystemPrompt.NotifyOnlyWordItalian)]
    [TestCase("en", AssistantSystemPrompt.AiSummaryWordEnglish, AssistantSystemPrompt.NotifyOnlyWordEnglish)]
    public void The_prompt_uses_the_words_of_the_UI(string language, string aiSummary, string notifyOnly)
    {
        using var texts = JsonDocument.Parse(File.ReadAllText(RepositoryPaths.UiI18nFile(language)));

        texts.RootElement.GetProperty(AiSummaryKey).GetString().ShouldBe(aiSummary);
        texts.RootElement.GetProperty(NotifyOnlyKey).GetString().ShouldBe(notifyOnly);
        AssistantSystemPrompt.Text.ShouldContain("\"" + aiSummary + "\"");
        AssistantSystemPrompt.Text.ShouldContain("\"" + notifyOnly + "\"");
    }
}
