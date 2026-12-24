// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Mcp.Tools;
using CogiArt.Auditus.Api.Application.Assistant.Skills;
using CogiArt.Auditus.Api.Application.Mcp;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Tests.Application;
using CogiArt.Auditus.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// Every MCP tool of the real application is classified as giving no text to third parties: the names of the offered tools equal a
/// fixed list, so a new or renamed tool fails until somebody has checked where its call sends text. The counter-proof adds one read
/// skill to the real catalogue and expects the same check to fail.
/// </summary>
[TestFixture]
public class McpToolTextClassificationTests
{
    private const string UnclassifiedToolName = "unclassified_tool";

    private const string HowToClassify =
        "Connected apps rely on this list. Check whether a call of the tool passes text to a model, an embedding provider, a web search, " +
        "a link, the mail provider or the bot, then classify it. If text goes outside, the tool does not belong in this list.";

    // Connected apps rely on this list. Written as literals on purpose: a renamed tool must not follow along by itself.
    private static readonly string[] ToolsGivingNoTextToThirdParties =
    [
        "list_notes", "count_notes", "search_notes", "get_note", "list_failed_messages", "list_bulk_messages", "list_accounts",
        "get_pipeline_status", "get_token_budget", "get_assistant_state", "explain_auditus",
    ];

    private AuditusApiFactory _factory = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = new AuditusApiFactory();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown() => _factory.Dispose();

    [Test]
    public async Task The_tools_of_the_real_application_are_exactly_the_classified_ones()
    {
        await using var scope = _factory.Services.CreateAsyncScope();

        var offered = scope.ServiceProvider.GetServices<IKcMcpTool>()
            .Concat(scope.ServiceProvider.GetServices<IKcMcpToolSource>().SelectMany(source => source.Tools));

        AssertAllClassified(NamesOf(offered));
    }

    [Test]
    public async Task One_more_read_skill_in_the_real_catalogue_fails_the_check()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var extra = new ConfigurableAssistantSkill(
            UnclassifiedToolName, McpExposure.Read, (_, _) => Task.FromResult(SkillResult.Ok(new { })));
        var catalogue = new AssistantSkillCatalogue(
            [.. scope.ServiceProvider.GetRequiredService<AssistantSkillCatalogue>().Skills, extra]);
        await using var services = new ServiceCollection().AddSingleton(catalogue).BuildServiceProvider();
        var source = new AuditusMcpToolSource(
            services,
            scope.ServiceProvider.GetRequiredService<McpSkillCallHandler>(),
            scope.ServiceProvider.GetRequiredService<McpCurrentCall>(),
            NullLogger<AuditusMcpToolSource>.Instance);

        var names = NamesOf(source.Tools);

        names.Count.ShouldBe(ToolsGivingNoTextToThirdParties.Length + 1);
        var failure = Should.Throw<ShouldAssertException>(() => AssertAllClassified(names));
        failure.Message.ShouldContain(UnclassifiedToolName);
    }

    private static List<string> NamesOf(IEnumerable<IKcMcpTool> tools) => tools.Select(tool => tool.Descriptor.Name).ToList();

    private static void AssertAllClassified(IReadOnlyCollection<string> offered)
    {
        var unclassified = offered.Except(ToolsGivingNoTextToThirdParties, StringComparer.Ordinal).ToList();
        var missing = ToolsGivingNoTextToThirdParties.Except(offered, StringComparer.Ordinal).ToList();

        (unclassified.Count + missing.Count).ShouldBe(
            0,
            $"Not classified: [{string.Join(", ", unclassified)}]. Listed but not offered: [{string.Join(", ", missing)}]. {HowToClassify}");
    }
}
