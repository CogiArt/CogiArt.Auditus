// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Common.Api.Mcp.Auth;
using CogiArt.Common.Api.Mcp.Tools;
using CogiArt.Auditus.Api.Application.Assistant.Skills;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Mcp;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Services.Assistant.Pseudonymization;
using CogiArt.Auditus.Tests.Api;
using CogiArt.Auditus.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

using CogiArt.Common.Api.Mcp.Tokens;

using NSubstitute;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// Auditus' tools for the library, without the protocol: exactly the skills that declare <see cref="McpExposure.Read"/> and are
/// read-only become tools, in catalogue order (a hidden skill, a proposing one and an action are no tool for any token, so none of them
/// can ever run over MCP; a skill that is neither read-only nor an action the catalogue refuses itself); each tool carries the skill's name, description and the schema of the
/// shared schema builder with the hints read-only, not destructive, idempotent and closed-world; a call masks by the token's scope
/// (only <see cref="McpScopes.Unmasked"/> shows real values) and reports its outcome and tool name to the recorded call of the request.
/// </summary>
[TestFixture]
public class AuditusMcpToolSourceTests
{
    private const string Person = "Anna Meier";
    private const string ListName = "list_people";
    private const string SearchName = "search_people";

    private LogCapture _logs = null!;
    private McpPseudonymMapStore _maps = null!;

    [SetUp]
    public void SetUp()
    {
        _logs = new LogCapture();
        _maps = new McpPseudonymMapStore(new AdjustableTimeProvider(new DateTimeOffset(2026, 12, 3, 9, 0, 0, TimeSpan.Zero)));
    }

    [Test]
    public void Only_the_read_skills_that_are_read_only_become_tools_in_catalogue_order()
    {
        var hidden = Skill("hidden_skill", McpExposure.Hidden);
        var proposes = Skill("proposing_skill", McpExposure.Propose);
        IAssistantSkill[] skills =
            [Skill(SearchName, McpExposure.Read), hidden, proposes, new ConfigurableActionSkill("action_skill"), Skill(ListName, McpExposure.Read)];

        var source = SourceFor(skills, new McpCurrentCall());

        source.Tools.Select(tool => tool.Descriptor.Name).ShouldBe([SearchName, ListName]);
        hidden.Started.ShouldBe(0);
        proposes.Started.ShouldBe(0);
    }

    [Test]
    public void A_skill_that_is_neither_read_only_nor_an_action_never_reaches_the_tool_source()
    {
        Should.Throw<InvalidOperationException>(() => SourceFor([new WritingReadSkill("writing_skill")], new McpCurrentCall()));
    }

    [Test]
    public void Every_tool_carries_the_skill_description_the_shared_schema_and_the_four_hints_of_a_read_only_tool()
    {
        var search = new ConfigurableAssistantSkill(
            SearchName, McpExposure.Read, (_, _) => Task.FromResult(SkillResult.Ok(new { })),
            [new SkillParameter("words", "What to search for.", SkillParameterType.String, true)]);

        var tool = SourceFor([search], new McpCurrentCall()).Tools.ShouldHaveSingleItem();

        tool.Descriptor.Description.ShouldBe(search.Description);
        tool.Descriptor.InputSchema.GetRawText().ShouldBe(AssistantSkillSchemaBuilder.InputSchema(search).GetRawText());
        tool.Descriptor.Hints.ShouldBe(new McpToolHints(ReadOnly: true, Destructive: false, Idempotent: true, OpenWorld: false));
        tool.Descriptor.AllowedScopes.ShouldBeNull();
    }

    [TestCase(McpScopes.Masked, false)]
    [TestCase(McpScopes.Unmasked, true)]
    [TestCase(null, false)]
    public async Task A_call_masks_by_the_scope_and_reports_its_outcome_to_the_recorded_call(string? scope, bool seesTheName)
    {
        var current = new McpCurrentCall();
        var report = new McpCallReport();
        current.Begin(McpProtocolEra.Modern, report);
        var list = new ConfigurableAssistantSkill(
            ListName, McpExposure.Read, (_, _) => Task.FromResult(SkillResult.Ok(new { Items = new[] { new { SenderName = Person } } })));
        var tool = SourceFor([list], current).Tools.ShouldHaveSingleItem();

        var result = await tool.CallAsync(
            new McpToolCall(new McpCaller(Guid.NewGuid(), SingleRowIds.OwnerAccount, scope), new Dictionary<string, JsonElement>()),
            CancellationToken.None);

        result.IsError.ShouldBeFalse();
        (result.Data!.ToJsonString().Contains(Person, StringComparison.Ordinal)).ShouldBe(seesTheName);
        report.Outcome.ShouldBe(McpCallOutcome.Ok);
        report.Tool.ShouldBe(ListName);
        report.ReportedByTool.ShouldBeTrue();
    }

    private AuditusMcpToolSource SourceFor(IEnumerable<IAssistantSkill> skills, McpCurrentCall current)
    {
        var dictionary = new FixedPseudonymDictionarySource(PseudonymDictionary.Build([Person], [], []));
        var handler = new McpSkillCallHandler(
            new McpSessionFactory(dictionary, _maps),
            _maps,
            new McpTokenCallGate(McpCallLimits.Default),
            McpCallLimits.Default,
            new McpReadableNames(new McpSameMachineAccess(false), Substitute.For<IMcpTokenRepository>()),
            new CapturingLogger<McpSkillCallHandler>(_logs));
        var services = new ServiceCollection().AddSingleton(new AssistantSkillCatalogue(skills)).BuildServiceProvider();
        return new AuditusMcpToolSource(services, handler, current, new CapturingLogger<AuditusMcpToolSource>(_logs));
    }

    private static ConfigurableAssistantSkill Skill(string name, McpExposure exposure) =>
        new(name, exposure, (_, _) => Task.FromResult(SkillResult.Ok(new { })));

    private sealed class WritingReadSkill(string name)
        : ConfigurableAssistantSkill(name, McpExposure.Read, (_, _) => Task.FromResult(SkillResult.Ok(new { })))
    {
        public override bool IsReadOnly => false;
    }
}
