// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Common.Api.Mcp.Tools;
using CogiArt.Auditus.Api.Application.Assistant.Skills;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Mcp;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Services.Assistant.Pseudonymization;
using CogiArt.Auditus.Tests.Application;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// Tools over the real MCP protocol on the application's own pipeline (SDK client, no database, skills are test doubles): the tool list
/// holds exactly the read skills, annotated read-only and closed-world, with the schema of the shared schema builder, and neither a
/// hidden skill nor a proposing one; a masked call returns a placeholder that works in the next call; a proposing skill and an unknown
/// name answer UnknownTool; a second call of one token that waits too long is the protocol error -32603 with the busy text; a failing
/// dictionary is the protocol error with the fixed text and nothing of the exception; a long result is cut.
/// </summary>
[TestFixture]
public class McpToolCallApiTests
{
    private const string Person = "Anna Meier";
    private const string Words = "words";
    private const string ListName = "list_people";
    private const string SearchName = "search_people";
    private const string BlockName = "block_skill";
    private const string HiddenName = "hidden_skill";
    private const string ActionName = "action_skill";
    private const string ProposeName = "propose_skill";
    private const int LongTextChars = 20_000;
    private static readonly TimeSpan Short = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan Long = TimeSpan.FromSeconds(30);

    private McpPipelineTestHost _host = null!;
    private ConfigurableAssistantSkill _search = null!;
    private TaskCompletionSource _release = null!;
    private TaskCompletionSource _blocked = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        _search = new ConfigurableAssistantSkill(
            SearchName, McpExposure.Read, (arguments, _) => Task.FromResult(SkillResult.Ok(new { Echo = arguments[Words] })),
            [new SkillParameter(Words, "What to search for.", SkillParameterType.String, true)]);
        IAssistantSkill[] skills =
        [
            new ConfigurableAssistantSkill(
                ListName, McpExposure.Read,
                (_, _) => Task.FromResult(SkillResult.Ok(new { Items = new[] { new { SenderName = Person } } }))),
            _search,
            new ConfigurableAssistantSkill(
                BlockName, McpExposure.Read,
                async (_, _) =>
                {
                    _blocked.TrySetResult();
                    await _release.Task;
                    return SkillResult.Ok(new { Done = true });
                }),
            new ConfigurableAssistantSkill(
                "long_skill", McpExposure.Read, (_, _) => Task.FromResult(SkillResult.Ok(new { Body = new string('x', LongTextChars) }))),
            new ConfigurableAssistantSkill(HiddenName, McpExposure.Hidden, (_, _) => Task.FromResult(SkillResult.Ok(new { }))),
            new ConfigurableAssistantSkill(ProposeName, McpExposure.Propose, (_, _) => Task.FromResult(SkillResult.Ok(new { }))),
            new ConfigurableActionSkill(ActionName),
        ];
        _host = await McpPipelineTestHost.StartAsync(
            skills: skills, limits: new McpCallLimits(Short, Long), dictionary: PseudonymDictionary.Build([Person], [], []));
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown() => await _host.DisposeAsync();

    [SetUp]
    public async Task SetUp()
    {
        _release = new TaskCompletionSource();
        _blocked = new TaskCompletionSource();
        await _host.ResetAsync();
        _host.Settings.Enabled = true;
    }

    [TearDown]
    public void TearDown() => _release.TrySetResult();

    [Test]
    public async Task The_tool_list_is_exactly_the_read_skills_with_the_shared_schema_and_the_read_only_hints()
    {
        await using var client = await _host.ConnectAsync(await NewKeyAsync());

        var tools = await client.ListToolsAsync();

        tools.Select(tool => tool.Name).ShouldBe([ListName, SearchName, BlockName, "long_skill"], ignoreOrder: true);
        foreach (var tool in tools)
        {
            tool.ProtocolTool.Annotations!.ReadOnlyHint.ShouldBe(true);
            tool.ProtocolTool.Annotations.DestructiveHint.ShouldBe(false);
            tool.ProtocolTool.Annotations.IdempotentHint.ShouldBe(true);
            tool.ProtocolTool.Annotations.OpenWorldHint.ShouldBe(false);
        }

        var search = tools.Single(tool => tool.Name == SearchName).ProtocolTool.InputSchema;
        search.GetRawText().ShouldBe(AssistantSkillSchemaBuilder.InputSchema(_search).GetRawText());
        search.GetProperty("required").EnumerateArray().Select(item => item.GetString()).ShouldBe([Words]);
        search.GetProperty("additionalProperties").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task A_masked_call_returns_a_placeholder_that_works_in_the_next_call()
    {
        await using var client = await _host.ConnectAsync(await NewKeyAsync());

        var startedBefore = _search.Started;

        var listed = await client.CallToolAsync(ListName);
        var placeholder = DataOf(listed).GetProperty("items")[0].GetProperty("senderName").GetString()!;
        var searched = await client.CallToolAsync(SearchName, new Dictionary<string, object?> { [Words] = placeholder });

        listed.IsError.ShouldNotBe(true);
        TextOf(listed).ShouldNotContain(Person);
        placeholder.ShouldStartWith("NAME-");
        searched.IsError.ShouldNotBe(true);
        _search.Started.ShouldBe(startedBefore + 1);
    }

    [Test]
    public async Task Every_successful_result_is_in_the_untrusted_frame_with_the_notice_of_the_chat()
    {
        await using var client = await _host.ConnectAsync(await NewKeyAsync());

        var listed = await client.CallToolAsync(ListName);

        var frame = JsonDocument.Parse(TextOf(listed)).RootElement;
        frame.EnumerateObject().Select(property => property.Name)
            .ShouldBe([McpUntrustedFrame.FlagKey, McpUntrustedFrame.NoticeKey, McpUntrustedFrame.DataKey]);
        frame.GetProperty(McpUntrustedFrame.FlagKey).GetBoolean().ShouldBeTrue();
        frame.GetProperty(McpUntrustedFrame.NoticeKey).GetString().ShouldBe(ToolResultMarkers.UntrustedContentNotice);
    }

    [Test]
    public async Task An_unmasked_token_gets_the_real_value()
    {
        var (key, _) = await _host.Tokens.AddAsync(_host.NowUtc, McpScopes.Unmasked);
        await using var client = await _host.ConnectAsync(key);

        var listed = await client.CallToolAsync(ListName);

        listed.IsError.ShouldNotBe(true);
        DataOf(listed).GetProperty("items")[0].GetProperty("senderName").GetString().ShouldBe(Person);
    }

    [Test]
    public async Task A_proposing_skill_a_hidden_skill_an_action_and_an_unknown_name_are_the_protocol_error_invalid_params()
    {
        await using var client = await _host.ConnectAsync(await NewKeyAsync());

        foreach (var name in new[] { ProposeName, HiddenName, ActionName, "no_such_tool" })
        {
            var refused = await Should.ThrowAsync<McpProtocolException>(async () => await client.CallToolAsync(name));

            refused.ErrorCode.ShouldBe(McpErrorCode.InvalidParams);
            refused.Message.ShouldContain(McpToolTexts.UnknownTool);
            refused.Message.ShouldNotContain(name);
        }
    }

    [Test]
    public async Task A_second_call_of_one_token_that_waits_too_long_is_an_error_result_with_the_busy_code_and_text()
    {
        var key = await NewKeyAsync();
        await using var first = await _host.ConnectAsync(key);
        await using var second = await _host.ConnectAsync(key);
        var running = first.CallToolAsync(BlockName).AsTask();
        await _blocked.Task.WaitAsync(Long);

        var refused = await second.CallToolAsync(BlockName);
        _release.SetResult();

        refused.IsError.ShouldBe(true);
        var body = JsonDocument.Parse(TextOf(refused)).RootElement;
        body.GetProperty("error").GetString().ShouldBe(McpErrorCodes.Busy);
        body.GetProperty("message").GetString().ShouldBe(McpServerTexts.Busy);
        (await running).IsError.ShouldNotBe(true);
    }

    [Test]
    public async Task A_failing_dictionary_is_the_library_protocol_error_with_its_fixed_text_and_nothing_of_the_exception()
    {
        _host.DictionarySource.Failing = true;
        await using var client = await _host.ConnectAsync(await NewKeyAsync());

        var failed = await Should.ThrowAsync<McpProtocolException>(async () => await client.CallToolAsync(ListName));

        failed.ErrorCode.ShouldBe(McpErrorCode.InternalError);
        failed.Message.ShouldContain(McpToolTexts.InternalError);
        failed.Message.ShouldNotContain("dictionary source");
        string.Join('\n', _host.Logs.AllText).ShouldNotContain("dictionary source");
    }

    [Test]
    public async Task A_result_over_the_limit_of_the_chat_is_cut_with_the_library_notice()
    {
        await using var client = await _host.ConnectAsync(await NewKeyAsync());

        var result = await client.CallToolAsync("long_skill");

        result.IsError.ShouldNotBe(true);
        TextOf(result).ShouldEndWith(McpToolTexts.Truncated);
        TextOf(result).Length.ShouldBe(AssistantDefaults.MaxToolResultChars + McpToolTexts.Truncated.Length);
        TextOf(result).ShouldStartWith($"{{\"{McpUntrustedFrame.FlagKey}\":true");
    }

    private async Task<string> NewKeyAsync() => (await _host.Tokens.AddAsync(_host.NowUtc)).PlainKey;

    private static JsonElement DataOf(CallToolResult result) =>
        JsonDocument.Parse(TextOf(result)).RootElement.GetProperty(McpUntrustedFrame.DataKey);

    private static string TextOf(CallToolResult result) => result.Content.OfType<TextContentBlock>().Single().Text;
}
