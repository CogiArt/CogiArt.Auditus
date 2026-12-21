// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Common.Api.Mcp;
using CogiArt.Auditus.Api.Application.Assistant.Skills;
using CogiArt.Auditus.Api.Application.Mcp;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services.Assistant.Pseudonymization;
using CogiArt.Auditus.Tests.Application;
using Microsoft.Net.Http.Headers;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The call log over the real MCP protocol on the application's own pipeline (no database): every request of a signed-in token writes
/// one row with the right method, tool, outcome, era and mask flag (tools/list, tools/call, resources/list, resources/read,
/// server/discover and initialize); an unknown tool (the library's protocol error InvalidParams) is logged as unknown and never under the
/// name the caller sent; a failing call is logged; a failing log never fails the call; requests that do not reach the protocol (401, 429) write no row; and no
/// row nor log line holds the key, a name or a note text; an unknown resource address, an unknown tool name and an unknown JSON-RPC
/// method reach the SDK (each answered as unknown; the SDK answers an unknown method with HTTP 404 and the JSON-RPC error -32601) and none of the three caller strings appears in any log line.
/// </summary>
[TestFixture]
public class McpCallLogApiTests
{
    private const string Person = "Anna Meier";
    private const string ListName = "list_people";
    private const string FailingName = "failing_skill";
    private const string Foreign = "secret_tool_name";
    private const string Secret = "exception-secret-9921";
    private const string ForeignResource = "auditus://knowledge/secret_resource_5113";
    private const string ForeignTool = "secret_tool_7730";
    private const string ForeignMethod = "secret/method_4402";
    private const string LongName = "long_skill";
    private const int LongTextChars = 20_000;

    private McpPipelineTestHost _host = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        var skills = new CogiArt.Auditus.Api.Application.Interfaces.IAssistantSkill[]
        {
            new ConfigurableAssistantSkill(
                ListName, McpExposure.Read,
                (_, _) => Task.FromResult(SkillResult.Ok(new { Items = new[] { new { SenderName = Person } } }))),
            new ConfigurableAssistantSkill(
                FailingName, McpExposure.Read, (_, _) => throw new InvalidOperationException($"{Person} {Secret}")),
            new ConfigurableAssistantSkill(
                LongName, McpExposure.Read, (_, _) => Task.FromResult(SkillResult.Ok(new { Body = new string('x', LongTextChars) }))),
        };
        _host = await McpPipelineTestHost.StartAsync(skills: skills, dictionary: PseudonymDictionary.Build([Person], [], []));
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown() => await _host.DisposeAsync();

    [SetUp]
    public async Task SetUp()
    {
        await _host.ResetAsync();
        _host.Settings.Enabled = true;
    }

    [Test]
    public async Task Every_method_of_a_modern_client_writes_one_row_with_the_right_shape()
    {
        var (key, token) = await _host.Tokens.AddAsync(_host.NowUtc);
        await using (var client = await _host.ConnectAsync(key))
        {
            await client.ListToolsAsync();
            await client.CallToolAsync(ListName);
            await Should.ThrowAsync<McpProtocolException>(async () => await client.CallToolAsync(Foreign));
            await client.ListResourcesAsync();
            await client.ReadResourceAsync($"{McpDefaults.KnowledgeUriPrefix}external_ai_tools");
        }

        var rows = _host.CallLog.Entries;

        rows.Select(row => row.Method).ShouldBe(
        [
            McpCallMethod.ServerDiscover, McpCallMethod.ToolsList, McpCallMethod.ToolsCall, McpCallMethod.ToolsCall,
            McpCallMethod.ResourcesList, McpCallMethod.ResourcesRead,
        ]);
        rows.ShouldAllBe(row => row.TokenId == token.Id && row.ProtocolEra == McpProtocolEra.Modern && row.Masked);
        rows[2].Tool.ShouldBe(ListName);
        rows[2].Outcome.ShouldBe(McpCallOutcome.Ok);
        rows[2].ResultChars.ShouldBeGreaterThan(0);
        rows[3].Tool.ShouldBe("unknown");
        rows[3].Outcome.ShouldBe(McpCallOutcome.UnknownTool);
        rows[5].Outcome.ShouldBe(McpCallOutcome.Ok);
        rows.Where(row => row.Method is McpCallMethod.ToolsList or McpCallMethod.ResourcesList).ShouldAllBe(row => row.Outcome == McpCallOutcome.Ok);
    }

    [Test]
    public async Task A_result_the_library_cut_at_the_limit_is_logged_as_truncated_with_the_length_sent()
    {
        var (key, _) = await _host.Tokens.AddAsync(_host.NowUtc);
        await using (var client = await _host.ConnectAsync(key))
        {
            (await client.CallToolAsync(LongName)).IsError.ShouldNotBe(true);
        }

        var row = _host.CallLog.Entries.Single(entry => entry.Method == McpCallMethod.ToolsCall);

        row.Tool.ShouldBe(LongName);
        row.Outcome.ShouldBe(McpCallOutcome.Truncated);
        row.ResultChars.ShouldBe(CogiArt.Auditus.Api.Application.Constants.AssistantDefaults.MaxToolResultChars
            + CogiArt.Common.Api.Mcp.Tools.McpToolTexts.Truncated.Length);
    }

    [Test]
    public async Task A_legacy_client_writes_an_initialize_row_in_the_legacy_era()
    {
        var (key, _) = await _host.Tokens.AddAsync(_host.NowUtc);
        await using (var client = await _host.ConnectAsync(key, McpPipelineTestHost.LegacyProtocolVersion))
        {
            await client.ListToolsAsync();
        }

        var rows = _host.CallLog.Entries;

        rows.Select(row => row.Method).ShouldBe([McpCallMethod.Initialize, McpCallMethod.ToolsList]);
        rows.ShouldAllBe(row => row.ProtocolEra == McpProtocolEra.Legacy);
    }

    [Test]
    public async Task An_unknown_resource_and_a_failing_skill_are_logged_without_what_the_caller_sent()
    {
        var (key, _) = await _host.Tokens.AddAsync(_host.NowUtc);
        await using var client = await _host.ConnectAsync(key);

        await Should.ThrowAsync<McpProtocolException>(async () => await client.ReadResourceAsync($"{McpDefaults.KnowledgeUriPrefix}{Foreign}"));
        (await client.CallToolAsync(FailingName)).IsError.ShouldBe(true);

        var rows = _host.CallLog.Entries.Where(row => row.Method is McpCallMethod.ResourcesRead or McpCallMethod.ToolsCall).ToList();
        rows[0].Outcome.ShouldBe(McpCallOutcome.ResourceNotFound);
        rows[0].Tool.ShouldBeNull();
        rows[1].Tool.ShouldBe(FailingName);
        rows[1].Outcome.ShouldBe(McpCallOutcome.ToolFailed);
    }

    [Test]
    public async Task A_failing_call_log_never_fails_the_call_and_is_logged_by_exception_type()
    {
        var (key, _) = await _host.Tokens.AddAsync(_host.NowUtc);
        _host.CallLog.Failing = true;
        await using var client = await _host.ConnectAsync(key);

        var result = await client.CallToolAsync(ListName);

        result.IsError.ShouldNotBe(true);
        _host.CallLog.Entries.ShouldBeEmpty();
        _host.Logs.Messages.ShouldContain(message => message.Contains(nameof(InvalidOperationException), StringComparison.Ordinal));
    }

    [Test]
    public async Task Requests_that_never_reach_the_protocol_write_no_row()
    {
        var (key, _) = await _host.Tokens.AddAsync(_host.NowUtc);
        using (var unauthorised = new HttpRequestMessage(HttpMethod.Post, "/mcp") { Content = McpPipelineTestHost.JsonBody() })
        {
            (await _host.Client.SendAsync(unauthorised)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        for (var call = 0; call <= KcMcpLimits.DefaultCallsPerToken; call++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/mcp") { Content = McpPipelineTestHost.JsonBody() };
            request.Headers.TryAddWithoutValidation(HeaderNames.Authorization, $"Bearer {key}");
            await _host.Client.SendAsync(request);
        }

        _host.CallLog.Entries.Count.ShouldBeLessThanOrEqualTo(KcMcpLimits.DefaultCallsPerToken);
    }

    [Test]
    public async Task Neither_the_rows_nor_the_log_hold_the_key_a_name_or_an_exception_text()
    {
        var (key, token) = await _host.Tokens.AddAsync(_host.NowUtc);
        await using (var client = await _host.ConnectAsync(key))
        {
            await client.CallToolAsync(ListName);
            (await client.CallToolAsync(FailingName)).IsError.ShouldBe(true);
            await Should.ThrowAsync<McpProtocolException>(async () => await client.CallToolAsync(Foreign));
        }

        var rows = string.Join('\n', _host.CallLog.Entries.Select(Describe));

        foreach (var forbidden in new[] { key, token.TokenHash, Person, "Meier", Secret, Foreign })
        {
            rows.ShouldNotContain(forbidden);
            var leaking = _host.Logs.Entries.Where(entry => entry.Message.Contains(forbidden, StringComparison.OrdinalIgnoreCase)).Select(entry => $"{entry.Category}: {entry.Template}").ToList();
            leaking.ShouldBeEmpty();
        }
    }

    [Test]
    public async Task No_log_line_holds_an_unknown_resource_address_tool_name_or_method_the_caller_sent()
    {
        var (key, _) = await _host.Tokens.AddAsync(_host.NowUtc);
        await using (var client = await _host.ConnectAsync(key))
        {
            var resource = await Should.ThrowAsync<McpProtocolException>(() => client.ReadResourceAsync(ForeignResource).AsTask());
            var tool = await Should.ThrowAsync<McpProtocolException>(async () => await client.CallToolAsync(ForeignTool));
            var method = await Should.ThrowAsync<HttpRequestException>(
                () => client.SendRequestAsync(new JsonRpcRequest { Method = ForeignMethod }, CancellationToken.None));

            resource.ErrorCode.ShouldBe(McpErrorCode.ResourceNotFound);
            tool.ErrorCode.ShouldBe(McpErrorCode.InvalidParams);
            method.StatusCode.ShouldBe(HttpStatusCode.NotFound);
            method.Message.ShouldContain($"\"code\":{(int)McpErrorCode.MethodNotFound}");
        }

        var text = string.Join('\n', _host.Logs.AllText);
        foreach (var forbidden in new[] { ForeignResource, "secret_resource_5113", ForeignTool, ForeignMethod, "method_4402" })
        {
            text.ShouldNotContain(forbidden, Case.Insensitive);
        }
    }

    private static string Describe(McpCallLogEntry row) =>
        $"{row.Method} {row.Tool} {row.Outcome} {row.ResultChars} {row.Masked} {row.ProtocolEra} {row.TokenId}";
}
