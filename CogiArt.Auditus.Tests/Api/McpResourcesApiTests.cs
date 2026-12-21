// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Assistant;
using CogiArt.Auditus.Api.Application.Mcp;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The knowledge texts as MCP resources, over the real protocol on the whole application (<see cref="McpPipelineTestHost"/>): the list holds one
/// entry per topic at <c>auditus://knowledge/&lt;name&gt;</c> and nothing else; a read returns the unchanged text of the topic as
/// markdown; an unknown name, a foreign prefix and a path trick are the protocol error ResourceNotFound whose message never repeats the
/// requested address.
/// </summary>
[TestFixture]
public class McpResourcesApiTests
{
    private const string Foreign = "auditus://knowledge/../secret-marker-7731";

    private readonly AuditusKnowledgeCatalogue _knowledge = new();
    private McpPipelineTestHost _host = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp() => _host = await McpPipelineTestHost.StartAsync();

    [OneTimeTearDown]
    public async Task OneTimeTearDown() => await _host.DisposeAsync();

    [SetUp]
    public async Task SetUp()
    {
        await _host.ResetAsync();
        _host.Settings.Enabled = true;
    }

    [Test]
    public async Task The_list_holds_one_resource_per_topic_and_nothing_else()
    {
        await using var client = await _host.ConnectAsync((await _host.Tokens.AddAsync(_host.NowUtc)).PlainKey);

        var resources = await client.ListResourcesAsync();

        resources.Select(resource => resource.Uri).ShouldBe(
            Enum.GetValues<AuditusKnowledgeTopic>().Select(topic => $"{McpDefaults.KnowledgeUriPrefix}{_knowledge.NameOf(topic)}"),
            ignoreOrder: true);
        resources.ShouldAllBe(resource => resource.MimeType == McpDefaults.KnowledgeMimeType);
    }

    [Test]
    public async Task A_read_returns_the_unchanged_text_of_the_topic()
    {
        await using var client = await _host.ConnectAsync((await _host.Tokens.AddAsync(_host.NowUtc)).PlainKey);

        foreach (var topic in Enum.GetValues<AuditusKnowledgeTopic>())
        {
            var read = await client.ReadResourceAsync($"{McpDefaults.KnowledgeUriPrefix}{_knowledge.NameOf(topic)}");

            read.Contents.Single().ShouldBeOfType<TextResourceContents>().Text.ShouldBe(_knowledge.Read(topic));
        }
    }

    [Test]
    public async Task An_unknown_name_and_a_foreign_address_are_resource_not_found_without_the_address()
    {
        await using var client = await _host.ConnectAsync((await _host.Tokens.AddAsync(_host.NowUtc)).PlainKey);

        foreach (var uri in new[] { $"{McpDefaults.KnowledgeUriPrefix}no_such_topic", Foreign, "file:///etc/passwd", $"{McpDefaults.KnowledgeUriPrefix}" })
        {
            var refused = await Should.ThrowAsync<McpProtocolException>(async () => await client.ReadResourceAsync(uri));

            refused.ErrorCode.ShouldBe(McpErrorCode.ResourceNotFound);
            refused.Message.ShouldContain(McpServerTexts.ResourceNotFound);
            refused.Message.ShouldNotContain("secret-marker");
            refused.Message.ShouldNotContain("passwd");
            refused.Message.ShouldNotContain("no_such_topic");
        }
    }
}
