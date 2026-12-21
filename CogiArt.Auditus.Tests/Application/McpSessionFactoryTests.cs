// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Assistant;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Common.Api.Mcp.Auth;
using CogiArt.Auditus.Api.Application.Mcp;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Services.Assistant.Pseudonymization;
using CogiArt.Auditus.Tests.Api;
using NSubstitute;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// The masking of an MCP call follows the token alone: a masked token masks with a freshly built dictionary and the token's map, whatever
/// model the owner's assistant uses (the factory cannot even see it); only an unmasked token gets the pass-through session, and its
/// results are still cleaned of format characters; an unknown scope masks (the scope decides through
/// <see cref="McpCallContext.Of"/>).
/// </summary>
[TestFixture]
public class McpSessionFactoryTests
{
    private const string Sender = "Anna Meier";

    private IPseudonymDictionarySource _source = null!;
    private McpPseudonymMapStore _store = null!;
    private McpSessionFactory _factory = null!;

    [SetUp]
    public void SetUp()
    {
        _source = Substitute.For<IPseudonymDictionarySource>();
        _source.BuildAsync(Arg.Any<CancellationToken>()).Returns(_ => PseudonymDictionary.Build([Sender], [], []));
        _store = new McpPseudonymMapStore(new AdjustableTimeProvider(new DateTimeOffset(2026, 12, 3, 9, 0, 0, TimeSpan.Zero)));
        _factory = new McpSessionFactory(_source, _store);
    }

    [Test]
    public void The_factory_depends_on_no_model_resolver()
    {
        typeof(McpSessionFactory).GetConstructors().SelectMany(constructor => constructor.GetParameters())
            .Select(parameter => parameter.ParameterType)
            .ShouldBe([typeof(IPseudonymDictionarySource), typeof(McpPseudonymMapStore)]);
    }

    [Test]
    public async Task A_masked_token_masks_and_keeps_its_tokens_over_two_calls()
    {
        var tokenId = Guid.NewGuid();

        var first = await _factory.CreateAsync(tokenId, true, CancellationToken.None);
        var second = await _factory.CreateAsync(tokenId, true, CancellationToken.None);

        first.IsActive.ShouldBeTrue();
        var minted = first.PseudonymizeText(Sender);
        minted.ShouldNotContain("Meier");
        second.PseudonymizeText(Sender).ShouldBe(minted);
        second.RestoreText(minted).ShouldBe(Sender);
        await _source.Received(2).BuildAsync(CancellationToken.None);
    }

    [Test]
    public async Task An_unknown_scope_masks()
    {
        var context = McpCallContext.Of(new McpCaller(Guid.NewGuid(), SingleRowIds.OwnerAccount, "write"), McpProtocolEra.Modern);

        var session = await _factory.CreateAsync(context.TokenId, context.IsMasked, CancellationToken.None);

        session.IsActive.ShouldBeTrue();
    }

    [Test]
    public async Task An_unmasked_token_passes_names_through_but_format_characters_are_still_removed()
    {
        var session = await _factory.CreateAsync(Guid.NewGuid(), false, CancellationToken.None);

        session.ShouldBeOfType<PassThroughPseudonymSession>();
        var masked = AssistantResultMasker.Mask(new { Summary = "Anna​ Meier" }, auditusAuthored: false, session);
        var summary = masked!["summary"]!.GetValue<string>();
        summary.ShouldNotContain("​");
        summary.ShouldContain("Meier");
        await _source.DidNotReceive().BuildAsync(Arg.Any<CancellationToken>());
    }
}
