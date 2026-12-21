// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Assistant.Skills;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Mcp;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Tests.Application;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The protocol smoke test for both eras on the whole application (<see cref="McpPipelineTestHost"/>): a client pinned to 2026-07-28, one that
/// probes <c>server/discover</c> and one that forces the legacy <c>initialize</c> handshake all connect, see the same tools and read
/// the same server instructions (the owner's text of decision D7); the server advertises tools and resources and no prompts.
/// </summary>
[TestFixture]
public class McpProtocolSmokeTests
{
    private const string ToolName = "list_people";

    private McpPipelineTestHost _host = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        IAssistantSkill[] skills =
        [
            new ConfigurableAssistantSkill(ToolName, McpExposure.Read, (_, _) => Task.FromResult(SkillResult.Ok(new { }))),
            new ConfigurableActionSkill("action_skill"),
        ];
        _host = await McpPipelineTestHost.StartAsync(skills: skills);
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown() => await _host.DisposeAsync();

    [SetUp]
    public async Task SetUp()
    {
        await _host.ResetAsync();
        _host.Settings.Enabled = true;
    }

    [TestCase(McpPipelineTestHost.ModernProtocolVersion)]
    [TestCase(McpPipelineTestHost.LegacyProtocolVersion)]
    [TestCase(null)]
    public async Task Each_client_sees_the_same_tools_instructions_and_capabilities(string? version)
    {
        await using var client = await _host.ConnectAsync((await _host.Tokens.AddAsync(_host.NowUtc)).PlainKey, version);

        var tools = await client.ListToolsAsync();

        tools.Select(tool => tool.Name).ShouldBe([ToolName]);
        client.ServerInstructions.ShouldBe(McpServerTexts.Instructions);
        client.ServerInfo.Name.ShouldBe("cogiart-auditus");
        client.ServerInfo.Version.ShouldBe(ProductVersion.Current);
        client.ServerCapabilities.Tools.ShouldNotBeNull();
        client.ServerCapabilities.Resources.ShouldNotBeNull();
        client.ServerCapabilities.Prompts.ShouldBeNull();
    }

    [Test]
    public void The_instructions_name_the_placeholders_void_them_after_a_renewal_or_a_pause_and_say_nothing_about_proposals()
    {
        McpServerTexts.Instructions.ShouldContain("NAME-0001");
        McpServerTexts.Instructions.ShouldContain("renewed, or after a pause of hours, every placeholder from earlier answers is void");
        McpServerTexts.Instructions.ToLowerInvariant().ShouldNotContain("propos");
    }
}
