// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Models.Assistant;
using CogiArt.Auditus.Api.Domain.Services.Assistant;
using CogiArt.Auditus.Api.Domain.Services.Assistant.Providers;
using CogiArt.Auditus.Api.Infrastructure.Services.Assistant.Providers.Anthropic;
using CogiArt.Auditus.Api.Infrastructure.Services.Assistant.Providers.Generic;
using CogiArt.Auditus.Tests.Application;
using CogiArt.Auditus.Tests.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// The wire test of the mail processing, one per call site: the bytes that would leave for a cloud model hold no name, address or
/// number, the note holds the real values again, and a local model gets the message as it is. Nothing leaves the machine and every
/// value is invented.
/// </summary>
[TestFixture]
public class MailMaskWireTests
{
    private const string CloudUrl = "https://llm.example.test/v1/";
    private const string ModelId = "test-model";
    private const string Known = "Beat Zumstein";
    private const string Body =
        "Hallo, hier Anna Meier, Hauptstrasse 5, 8004 Zürich. Ruf mich an: 079 123 45 67 oder anna.meier@example.net.\n"
        + "Konto CH93 0076 2011 6238 5295 7, AHV 7561234567897. Beat Zumstein weiss Bescheid, siehe https://example.org/invented-path.";

    private static readonly string[] Forbidden =
        ["Anna", "Meier", "Zumstein", "Hauptstrasse", "8004", "123 45 67", "example.net", "CH93", "0076", "7561234567897", "example.org", "invented-path"];

    private static readonly IReadOnlySet<string> NoExclusions = new HashSet<string>(StringComparer.Ordinal);

    [TestCase(false, false)]
    [TestCase(false, true)]
    [TestCase(true, false)]
    [TestCase(true, true)]
    public async Task Distilling_sends_no_personal_value_and_the_note_has_the_real_ones(bool anthropic, bool chat)
    {
        const string note =
            """{"topic":"Anruf NAME-0001","gist":"NAME-0001 wohnt ADDR-0001.","expectedAction":"TEL-0001 anrufen","deadline":null,"importance":3,"reason":"NAME-0001-1 fragt","language":"de","kind":"Request","briefing":"NAME-0001 bittet um einen Anruf."}""";
        var handler = new RecordingHttpMessageHandler(HttpStatusCode.OK, Answer(anthropic, note));
        var account = AiTestTargets.MailAccount();

        var outcome = await new MessageDistiller(TestMasks.Knowing(Known)).DistillAsync(
            Llm(anthropic, handler), account, AiTestTargets.RefOf(account), Message(chat), DistillerDefaults.DefaultNoteLanguage, true, NoExclusions, CancellationToken.None);

        ShouldHoldNothingPersonal(handler);
        var stored = outcome.Note.ShouldNotBeNull();
        stored.Topic.ShouldBe("Anruf Anna Meier");
        stored.Gist.ShouldBe("Anna Meier wohnt Hauptstrasse 5.");
        stored.ExpectedAction.ShouldBe("079 123 45 67 anrufen");
        stored.Reason.ShouldBe("Anna fragt");
        stored.Briefing.ShouldBe("Anna Meier bittet um einen Anruf.");
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task The_bulk_check_sends_no_personal_value(bool anthropic)
    {
        var handler = new RecordingHttpMessageHandler(HttpStatusCode.OK, Answer(anthropic, """{"deservesFullLook":true}"""));
        var account = AiTestTargets.MailAccount();

        var outcome = await new BulkRelevanceChecker(TestMasks.Knowing(Known)).CheckAsync(
            Llm(anthropic, handler), account, AiTestTargets.RefOf(account), Message(false), CancellationToken.None);

        outcome.DeservesFullLook.ShouldBe(true);
        ShouldHoldNothingPersonal(handler);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task A_local_model_gets_the_message_as_it_is(bool chat)
    {
        var requests = new List<LLMProviderRequest>();
        var provider = Substitute.For<ILLMProvider>();
        provider.ProcessAsync(Arg.Do<LLMProviderRequest>(requests.Add), Arg.Any<CancellationToken>())
            .Returns(new LLMProviderResponse { Content = """{"deservesFullLook":true}""" });
        var llm = new ConfiguredLlm(provider, ModelId, PlainPrompt.LocalBaseUrl);
        var account = AiTestTargets.MailAccount();
        var message = Message(chat);

        await new MessageDistiller(TestMasks.Knowing(Known)).DistillAsync(
            llm, account, AiTestTargets.RefOf(account), message, DistillerDefaults.DefaultNoteLanguage, false, NoExclusions, CancellationToken.None);
        await new BulkRelevanceChecker(TestMasks.Knowing(Known)).CheckAsync(llm, account, AiTestTargets.RefOf(account), message, CancellationToken.None);

        requests[0].Message.ShouldBe(chat ? PlainPrompt.Chat(message) : PlainPrompt.Mail(message));
        requests[0].SystemPrompt.ShouldBe(
            chat ? ChatDistillerPrompt.SystemText(DistillerDefaults.DefaultNoteLanguage) : DistillerPrompt.SystemText(DistillerDefaults.DefaultNoteLanguage));
        requests[0].Message.ShouldContain("Anna Meier");
        requests[^1].Message.ShouldBe(PlainPrompt.Bulk(message));
        requests[^1].SystemPrompt.ShouldBe(BulkRelevancePrompt.SystemText);
    }

    [Test]
    public async Task An_invented_code_is_asked_for_once_more_and_then_replaced_by_a_mark()
    {
        var handler = new RecordingHttpMessageHandler(HttpStatusCode.OK, Answer(false,
            """{"topic":"NAME-0099 fragt","gist":"G","expectedAction":null,"deadline":null,"importance":3,"reason":"R","language":"de","kind":"Request"}"""));
        var account = AiTestTargets.MailAccount();

        var outcome = await new MessageDistiller(TestMasks.Knowing(Known)).DistillAsync(
            Llm(false, handler), account, AiTestTargets.RefOf(account), Message(false), DistillerDefaults.DefaultNoteLanguage, false, NoExclusions, CancellationToken.None);

        ShouldHoldNothingPersonal(handler, DistillerDefaults.MaxAttempts);
        outcome.Note!.Topic.ShouldBe(PromptMask.WithheldValue + " fragt");
    }

    private static SourceMessage Message(bool chat) => new(
        1, "ext-1", "Anna Meier", "anna.meier@example.net", chat ? "Beat Zumstein" : "Offerte für Beat Zumstein", new DateTime(2027, 1, 1, 8, 0, 0, DateTimeKind.Utc),
        Body, false, chat ? MessagePlatform.Telegram : MessagePlatform.Mail, chat ? ChatContext.DirectMessage : null,
        chat ? [new ChatContextLine("ext-0", "Anna Meier", "Ich bin an der Hauptstrasse 5.")] : null);

    private static void ShouldHoldNothingPersonal(RecordingHttpMessageHandler handler, int requests = 1)
    {
        handler.Bodies.Count.ShouldBe(requests);
        foreach (var body in handler.Bodies)
        {
            ShouldHoldNothingPersonal(body);
        }
    }

    private static void ShouldHoldNothingPersonal(string body)
    {
        using var document = JsonDocument.Parse(body);
        var decoded = string.Join('\n', Strings(document.RootElement));
        decoded.ShouldContain("NAME-0001");
        decoded.ShouldContain("Codes such as");
        var withoutExample = decoded.Replace("Anna asks", string.Empty, StringComparison.Ordinal);
        foreach (var value in Forbidden)
        {
            withoutExample.ShouldNotContain(value, Case.Insensitive, value);
        }
    }

    private static IEnumerable<string> Strings(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.Object => element.EnumerateObject().SelectMany(property => Strings(property.Value)),
        JsonValueKind.Array => element.EnumerateArray().SelectMany(Strings),
        JsonValueKind.String => [element.GetString()!],
        _ => [],
    };

    private static string Answer(bool anthropic, string content) => anthropic
        ? JsonSerializer.Serialize(new { content = new[] { new { type = "text", text = content } }, usage = new { input_tokens = 1, output_tokens = 1 } })
        : JsonSerializer.Serialize(new { choices = new[] { new { message = new { role = "assistant", content } } }, usage = new { prompt_tokens = 1, completion_tokens = 1 } });

    private static ConfiguredLlm Llm(bool anthropic, HttpMessageHandler handler)
    {
        var services = new ServiceCollection();
        services.AddSingleton(typeof(ILogger<>), typeof(CapturingLogger<>));
        services.AddSingleton<LogCapture>();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        var type = anthropic ? typeof(AnthropicProvider) : typeof(GenericOpenAICompatibleProvider);
        var provider = (ILLMProvider)ActivatorUtilities.CreateInstance(services.BuildServiceProvider(), type, new HttpClient(handler));
        provider.Configure(new LLMProvider
        {
            ProviderId = anthropic ? "anthropic" : "ollama", ProviderName = "test", ApiKey = "test-key", BaseUrl = CloudUrl,
            ApiVersion = "2023-06-01", IsEnabled = true, RequiresApiKey = true,
        });
        return new ConfiguredLlm(provider, ModelId, anthropic ? null : CloudUrl);
    }
}
