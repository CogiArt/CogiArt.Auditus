// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Nodes;
using CogiArt.Auditus.Api.Application.Assistant.Resources;
using CogiArt.Auditus.Api.Application.Assistant.Skills;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Mcp;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Services.Assistant.Pseudonymization;
using CogiArt.Auditus.Tests.Api;
using CogiArt.Auditus.Tests.Infrastructure;
using CogiArt.Common.Api.Mcp.Tokens;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// One tool call of a connected tool, without the protocol (the frame and the length cut are the library's, see
/// <see cref="CogiArt.Auditus.Tests.Api.McpToolCallApiTests"/>; which skills are tools at all decides <see cref="AuditusMcpToolSource"/>,
/// see <see cref="AuditusMcpToolSourceTests"/>): arguments are restored through the token's own map and a placeholder of another token is
/// refused before the skill runs; the failure codes of the check chain arrive as codes only; a masked result carries placeholders, a
/// result with a name left in a key is withheld, a long result comes back whole; a call that runs too long answers TimedOut and a call
/// the caller abandons is not a timeout; a second call of one token waits and then answers Busy while another token is not blocked;
/// parallel calls of one token never run together and keep one placeholder per person; when the numbers of the map run out the map is
/// renewed and the call answers the list-again text; an unmasked token sees real values; a result with external content comes back
/// unframed after the masking and the fixed notice never trips the output net; an account list leaves out the notify-only accounts; no
/// model resolver is among its dependencies; nothing private reaches the log.
/// </summary>
[TestFixture]
public class McpSkillCallHandlerTests
{
    private const string Person = "Anna Meier";
    private const string Words = "words";
    private const string ListName = "list_people";
    private const string SearchName = "search_people";
    private const string Secret = "exception-secret-4711";
    private const int ManyEmails = 600;
    private const int FarTooManyEmails = 10_500;
    private const int SeededMails = 9498;
    private const int LongTextChars = 20_000;
    private const int ParallelCalls = 12;
    private const string UntrustedFlagKey = "untrustedExternalContent";
    private static readonly TimeSpan Short = TimeSpan.FromMilliseconds(200);
    private static readonly TimeSpan Long = TimeSpan.FromSeconds(30);

    private static readonly SkillParameter WordsParameter = new(Words, "What to search for.", SkillParameterType.String, true);

    private LogCapture _logs = null!;
    private McpPseudonymMapStore _maps = null!;
    private FixedPseudonymDictionarySource _dictionary = null!;
    private Dictionary<string, IAssistantSkill> _skills = null!;

    [SetUp]
    public void SetUp()
    {
        _skills = new Dictionary<string, IAssistantSkill>(StringComparer.Ordinal);
        _logs = new LogCapture();
        _maps = new McpPseudonymMapStore(new AdjustableTimeProvider(new DateTimeOffset(2026, 12, 3, 9, 0, 0, TimeSpan.Zero)), () => 0);
        _dictionary = new FixedPseudonymDictionarySource(PseudonymDictionary.Build([Person], [], []));
    }

    [Test]
    public async Task A_placeholder_from_one_call_restores_in_the_next_call_of_the_same_token_and_is_refused_for_another_token()
    {
        var search = new ConfigurableAssistantSkill(
            SearchName, McpExposure.Read, (arguments, _) => Task.FromResult(SkillResult.Ok(new { Echo = arguments[Words] })), [WordsParameter]);
        var handler = HandlerFor([PersonList(), search]);
        var tokenA = Context();
        var tokenB = Context();

        var listed = await CallAsync(handler, tokenA, ListName, null, CancellationToken.None);
        var placeholder = JsonDocument.Parse(TextOf(listed)).RootElement.GetProperty("items")[0].GetProperty("senderName").GetString()!;
        var again = await CallAsync(handler, tokenA, SearchName, Arguments((Words, placeholder)), CancellationToken.None);
        var foreign = await CallAsync(handler, tokenB, SearchName, Arguments((Words, placeholder)), CancellationToken.None);

        placeholder.ShouldStartWith("NAME-");
        TextOf(listed).ShouldNotContain(Person);
        again.IsError.ShouldBeFalse();
        search.Started.ShouldBe(1);
        foreign.IsError.ShouldBeTrue();
        foreign.Outcome.ShouldBe(McpCallOutcome.PseudonymRefused);
        TextOf(foreign).ShouldContain(AssistantSkillErrors.PseudonymRefused);
    }

    [Test]
    public async Task The_failure_codes_of_the_check_chain_arrive_as_codes_without_a_message()
    {
        var failing = new ConfigurableAssistantSkill(
            "failing_skill", McpExposure.Read, (_, _) => throw new InvalidOperationException(Secret));
        var notFound = new ConfigurableAssistantSkill(
            "missing_skill", McpExposure.Read, (_, _) => Task.FromResult(SkillResult.Failure(AssistantSkillErrors.InvalidId)));
        var needsWords = new ConfigurableAssistantSkill(
            SearchName, McpExposure.Read, (_, _) => Task.FromResult(SkillResult.Ok(new { })), [WordsParameter]);
        var handler = HandlerFor([failing, notFound, needsWords]);

        var threw = await CallAsync(handler, Context(), "failing_skill", null, CancellationToken.None);
        var coded = await CallAsync(handler, Context(), "missing_skill", null, CancellationToken.None);
        var invalid = await CallAsync(handler, Context(), SearchName, null, CancellationToken.None);

        threw.Outcome.ShouldBe(McpCallOutcome.ToolFailed);
        TextOf(threw).ShouldContain(AssistantSkillErrors.SkillFailed);
        TextOf(threw).ShouldNotContain(Secret);
        coded.Outcome.ShouldBe(McpCallOutcome.ToolFailed);
        TextOf(coded).ShouldContain(AssistantSkillErrors.InvalidId);
        invalid.Outcome.ShouldBe(McpCallOutcome.InvalidParameter);
        TextOf(invalid).ShouldContain(AssistantSkillErrors.InvalidParameter);
        TextOf(invalid).ShouldContain(Words);
        needsWords.Started.ShouldBe(0);
        _logs.AllText.ShouldAllBe(line => !line.Contains(Secret, StringComparison.Ordinal));
    }

    [Test]
    public async Task A_distill_authored_result_is_not_masked_and_a_name_left_in_a_key_is_withheld()
    {
        var knowledge = new ConfigurableAssistantSkill(
            "knowledge_skill", McpExposure.Read,
            (_, _) => Task.FromResult(SkillResult.Ok(new { Text = $"Anna Meier is only an example at https://example.org/x" }, isAuditusAuthored: true)));
        var leaking = new ConfigurableAssistantSkill(
            "leaking_skill", McpExposure.Read,
            (_, _) => Task.FromResult(SkillResult.Ok(new Dictionary<string, int> { [Person] = 1 })));
        var handler = HandlerFor([knowledge, leaking]);

        var authored = await CallAsync(handler, Context(), "knowledge_skill", null, CancellationToken.None);
        var withheld = await CallAsync(handler, Context(), "leaking_skill", null, CancellationToken.None);

        authored.IsError.ShouldBeFalse();
        TextOf(authored).ShouldContain("https://example.org/x");
        withheld.IsError.ShouldBeTrue();
        withheld.Outcome.ShouldBe(McpCallOutcome.ResultWithheld);
        TextOf(withheld).ShouldContain(McpServerTexts.ResultWithheld);
        TextOf(withheld).ShouldNotContain(Person);
    }

    [Test]
    public async Task A_result_over_the_limit_comes_back_whole_because_the_library_cuts_it()
    {
        var handler = HandlerFor([Plain("long_skill", new { Body = new string('x', LongTextChars) })]);

        var result = await CallAsync(handler, Context(), "long_skill", null, CancellationToken.None);

        result.IsError.ShouldBeFalse();
        result.Outcome.ShouldBe(McpCallOutcome.Ok);
        TextOf(result).Length.ShouldBeGreaterThan(LongTextChars);
        TextOf(result).Length.ShouldBeGreaterThan(AssistantDefaults.MaxToolResultChars);
    }

    [Test]
    public async Task A_call_that_runs_too_long_answers_timed_out_and_one_the_caller_abandons_is_no_timeout()
    {
        var hanging = new ConfigurableAssistantSkill(
            "hanging_skill", McpExposure.Read, async (_, token) =>
            {
                await Task.Delay(Timeout.Infinite, token);
                return SkillResult.Ok(new { });
            });
        var handler = HandlerFor([hanging], new McpCallLimits(Long, Short));
        var patient = HandlerFor([hanging], new McpCallLimits(Long, Long));

        var timedOut = await CallAsync(handler, Context(), "hanging_skill", null, CancellationToken.None);
        using var abandoned = new CancellationTokenSource(Short);
        var cancelled = () => CallAsync(patient, Context(), "hanging_skill", null, abandoned.Token);

        timedOut.IsError.ShouldBeTrue();
        timedOut.Outcome.ShouldBe(McpCallOutcome.TimedOut);
        TextOf(timedOut).ShouldContain(McpErrorCodes.TimedOut);
        await Should.ThrowAsync<OperationCanceledException>(cancelled);
    }

    [Test]
    public async Task A_second_call_of_one_token_waits_then_answers_busy_while_another_token_is_not_blocked_and_the_gate_frees_afterwards()
    {
        var release = new TaskCompletionSource();
        var started = new TaskCompletionSource();
        var blocking = new ConfigurableAssistantSkill(
            "blocking_skill", McpExposure.Read, async (_, _) =>
            {
                started.TrySetResult();
                await release.Task;
                return SkillResult.Ok(new { Done = true });
            });
        var handler = HandlerFor([blocking], new McpCallLimits(Short, Long));
        var token = Context();

        var first = CallAsync(handler, token, "blocking_skill", null, CancellationToken.None);
        await started.Task.WaitAsync(Long);
        var busy = await CallAsync(handler, token, "blocking_skill", null, CancellationToken.None);
        var other = CallAsync(handler, Context(), "blocking_skill", null, CancellationToken.None);
        release.SetResult();

        busy.IsError.ShouldBeTrue();
        busy.Outcome.ShouldBe(McpCallOutcome.Busy);
        busy.Data!["error"]!.GetValue<string>().ShouldBe(McpErrorCodes.Busy);
        busy.Data!["message"]!.GetValue<string>().ShouldBe(McpServerTexts.Busy);
        (await first).IsError.ShouldBeFalse();
        (await other).IsError.ShouldBeFalse();
        (await CallAsync(handler, token, "blocking_skill", null, CancellationToken.None)).IsError.ShouldBeFalse();
    }

    [Test]
    public async Task Parallel_calls_of_one_token_never_run_together_and_keep_one_placeholder_for_one_person()
    {
        var people = new ConfigurableAssistantSkill(
            ListName, McpExposure.Read,
            async (_, _) =>
            {
                await Task.Delay(TimeSpan.FromMilliseconds(10));
                return SkillResult.Ok(new { Items = new[] { new { SenderName = Person } } });
            });
        var handler = HandlerFor([people], new McpCallLimits(Long, Long));
        var token = Context();

        var results = await Task.WhenAll(Enumerable.Range(0, ParallelCalls)
            .Select(_ => Task.Run(() => CallAsync(handler, token, ListName, null, CancellationToken.None))));

        people.Started.ShouldBe(ParallelCalls);
        people.HighestRunning.ShouldBe(1);
        results.ShouldAllBe(result => !result.IsError);
        results.Select(result => TextOf(result)).Distinct().Count().ShouldBe(1);
        _maps.ToString().ShouldContain("maps = 1");
    }

    [Test]
    public async Task When_the_numbers_of_the_map_run_out_during_masking_the_map_is_renewed_and_the_call_answers_list_again()
    {
        var emails = new ConfigurableAssistantSkill(
            "emails_skill", McpExposure.Read,
            (_, _) => Task.FromResult(SkillResult.Ok(new { Items = Enumerable.Range(0, ManyEmails).Select(i => $"user{i}@example.org").ToArray() })));
        var handler = HandlerFor([emails]);
        var token = Context();
        SeedMails(token.TokenId);

        var refused = await CallAsync(handler, token, "emails_skill", null, CancellationToken.None);
        var renewed = await CallAsync(handler, token, "emails_skill", null, CancellationToken.None);

        refused.IsError.ShouldBeTrue();
        refused.Outcome.ShouldBe(McpCallOutcome.PseudonymRefused);
        TextOf(refused).ShouldContain(McpServerTexts.ListAgain);
        TextOf(refused).ShouldNotContain("example.org");
        renewed.IsError.ShouldBeFalse();
        TextOf(renewed).ShouldContain("MAIL-0001");
        TextOf(renewed).ShouldNotContain("example.org");
    }

    [Test]
    public async Task A_result_that_needs_more_numbers_than_a_whole_map_has_is_refused_every_time_and_never_leaks_a_value()
    {
        var emails = new ConfigurableAssistantSkill(
            "emails_skill", McpExposure.Read,
            (_, _) => Task.FromResult(SkillResult.Ok(new { Items = Enumerable.Range(0, FarTooManyEmails).Select(i => $"user{i}@example.org").ToArray() })));
        var handler = HandlerFor([emails]);
        var token = Context();

        var first = await CallAsync(handler, token, "emails_skill", null, CancellationToken.None);
        var second = await CallAsync(handler, token, "emails_skill", null, CancellationToken.None);

        first.Outcome.ShouldBe(McpCallOutcome.PseudonymRefused);
        second.Outcome.ShouldBe(McpCallOutcome.PseudonymRefused);
        (TextOf(first) + TextOf(second)).ShouldNotContain("example.org");
    }

    [Test]
    public async Task An_unmasked_token_sees_the_real_name_without_a_dictionary_and_a_masked_one_does_not()
    {
        var handler = HandlerFor([PersonList()]);

        var unmasked = await CallAsync(handler, Context(masked: false), ListName, null, CancellationToken.None);
        var buildsAfterUnmasked = _dictionary.Builds;
        var masked = await CallAsync(handler, Context(), ListName, null, CancellationToken.None);

        TextOf(unmasked).ShouldContain(Person);
        unmasked.Masked.ShouldBeFalse();
        buildsAfterUnmasked.ShouldBe(0);
        TextOf(masked).ShouldNotContain(Person);
        masked.Masked.ShouldBeTrue();
    }

    [Test]
    public async Task A_result_with_external_content_comes_back_unframed_after_the_masking_and_one_without_too()
    {
        var external = new ConfigurableAssistantSkill(
            ListName, McpExposure.Read,
            (_, _) => Task.FromResult(SkillResult.Ok(new { Items = new[] { new { SenderName = Person } } }, containsExternalContent: true)));
        var handler = HandlerFor([external, Plain(SearchName, new { Count = 2 })]);

        foreach (var masked in new[] { true, false })
        {
            var result = await CallAsync(handler, Context(masked), ListName, null, CancellationToken.None);
            var root = JsonDocument.Parse(TextOf(result)).RootElement;

            result.IsError.ShouldBeFalse();
            root.TryGetProperty(UntrustedFlagKey, out _).ShouldBeFalse();
            var sender = root.GetProperty("items")[0].GetProperty("senderName").GetString();
            if (masked)
            {
                sender.ShouldStartWith("NAME-");
            }
            else
            {
                sender.ShouldBe(Person);
            }
        }

        var plain = await CallAsync(handler, Context(), SearchName, null, CancellationToken.None);
        TextOf(plain).ShouldNotContain(UntrustedFlagKey);
        JsonDocument.Parse(TextOf(plain)).RootElement.GetProperty("count").GetInt32().ShouldBe(2);
    }

    [Test]
    public async Task The_fixed_notice_never_trips_the_output_net_even_when_a_name_of_the_dictionary_occurs_in_it()
    {
        const string nameInTheNotice = "Chat Message";
        _dictionary = new FixedPseudonymDictionarySource(PseudonymDictionary.Build([nameInTheNotice], [], []));
        var external = new ConfigurableAssistantSkill(
            ListName, McpExposure.Read, (_, _) => Task.FromResult(SkillResult.Ok(new { Count = 1 }, containsExternalContent: true)));
        var handler = HandlerFor([external]);
        var session = await new McpSessionFactory(_dictionary, _maps).CreateAsync(Guid.NewGuid(), true, CancellationToken.None);

        var result = await CallAsync(handler, Context(), ListName, null, CancellationToken.None);

        McpOutputNet.Withholds(session, JsonValue.Create(ToolResultMarkers.UntrustedContentNotice), auditusAuthored: false).ShouldBeTrue();
        result.IsError.ShouldBeFalse();
        result.Outcome.ShouldBe(McpCallOutcome.Ok);
        TextOf(result).ShouldContain("count");
    }

    [Test]
    public async Task An_account_list_leaves_out_the_notify_only_accounts_and_counts_again()
    {
        var accounts = new ConfigurableAssistantSkill(
            ListName, McpExposure.Read,
            (_, _) => Task.FromResult(SkillResult.Ok(
                AssistantListResult<AssistantAccountItem>.Of(
                [
                    new AssistantAccountItem(Guid.NewGuid(), "Mailbox", SourceKind.Imap, true, null, null, false, SourceProcessingMode.Distill),
                    new AssistantAccountItem(Guid.NewGuid(), "Quiet chat", SourceKind.Slack, true, null, null, false, SourceProcessingMode.NotifyOnly),
                ]),
                containsExternalContent: true)));
        var handler = HandlerFor([accounts]);

        var result = await CallAsync(handler, Context(masked: false), ListName, null, CancellationToken.None);
        var data = JsonDocument.Parse(TextOf(result)).RootElement;

        data.GetProperty("count").GetInt32().ShouldBe(1);
        data.GetProperty("total").GetInt32().ShouldBe(1);
        data.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("displayName").GetString()).ShouldBe(["Mailbox"]);
        TextOf(result).ShouldNotContain("Quiet chat");
    }

    [Test]
    public void The_handler_depends_on_no_model_resolver_or_provider()
    {
        var names = typeof(McpSkillCallHandler).GetConstructors().SelectMany(constructor => constructor.GetParameters())
            .Select(parameter => parameter.ParameterType.Name)
            .ToList();

        names.ShouldNotContain(nameof(IAssistantLlmResolver));
        names.ShouldNotContain("ILlmProviderFactory");
        names.ShouldBe(
        [
            nameof(McpSessionFactory), nameof(McpPseudonymMapStore), nameof(McpTokenCallGate),
            nameof(McpCallLimits), nameof(McpReadableNames), "ILogger`1",
        ]);
    }

    [Test]
    public async Task Nothing_private_reaches_the_log()
    {
        var failing = new ConfigurableAssistantSkill(
            "failing_skill", McpExposure.Read, (_, _) => throw new InvalidOperationException($"{Person} {Secret}"));
        var handler = HandlerFor([failing, PersonList()]);

        await CallAsync(handler, Context(), "failing_skill", null, CancellationToken.None);
        await CallAsync(handler, Context(), ListName, null, CancellationToken.None);

        var logs = string.Join('\n', _logs.AllText);
        logs.ShouldNotContain(Secret);
        logs.ShouldNotContain(Person);
        logs.ShouldNotContain("Meier");
    }

    private McpSkillCallHandler HandlerFor(IEnumerable<IAssistantSkill> skills, McpCallLimits? limits = null)
    {
        foreach (var skill in skills)
        {
            _skills[skill.Name] = skill;
        }

        var effective = limits ?? McpCallLimits.Default;
        return new McpSkillCallHandler(
            new McpSessionFactory(_dictionary, _maps),
            _maps,
            new McpTokenCallGate(effective),
            effective,
            new McpReadableNames(new McpSameMachineAccess(false), Substitute.For<IMcpTokenRepository>()),
            new CapturingLogger<McpSkillCallHandler>(_logs));
    }

    private void SeedMails(Guid tokenId)
    {
        var map = _maps.MapFor(tokenId);
        for (var index = 0; index < SeededMails; index++)
        {
            map.TokenFor(PseudonymKind.Mail, $"seed{index}@seed.example");
        }
    }

    private static ConfigurableAssistantSkill Plain(string name, object data) =>
        new(name, McpExposure.Read, (_, _) => Task.FromResult(SkillResult.Ok(data)));

    private static ConfigurableAssistantSkill PersonList() =>
        new(ListName, McpExposure.Read, (_, _) => Task.FromResult(SkillResult.Ok(new { Items = new[] { new { SenderName = Person } } })));

    private Task<McpToolCallResult> CallAsync(
        McpSkillCallHandler handler, McpCallContext context, string name, Dictionary<string, JsonElement>? arguments,
        CancellationToken cancellationToken) =>
        handler.CallAsync(context, _skills[name], arguments ?? [], cancellationToken);

    private static string TextOf(McpToolCallResult result) => result.Data?.ToJsonString() ?? string.Empty;

    private static McpCallContext Context(bool masked = true) => new(Guid.NewGuid(), masked, McpProtocolEra.Modern);

    private static Dictionary<string, JsonElement> Arguments(params (string Name, string Value)[] pairs) =>
        pairs.ToDictionary(pair => pair.Name, pair => JsonSerializer.SerializeToElement(pair.Value));
}
