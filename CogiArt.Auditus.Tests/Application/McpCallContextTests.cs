// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Mcp.Auth;
using CogiArt.Auditus.Api.Application.Mcp;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// The masking rule of a call, from the scope the library read off the signed-in token: only exactly <see cref="McpScopes.Unmasked"/>
/// shows real values; the default scope, no scope, another letter case and any unknown word mask. The call context keeps the token id
/// and the protocol era of the request.
/// </summary>
[TestFixture]
public class McpCallContextTests
{
    [TestCase(McpScopes.Unmasked, false)]
    [TestCase(McpScopes.Masked, true)]
    [TestCase(null, true)]
    [TestCase("", true)]
    [TestCase("Unmasked", true)]
    [TestCase("UNMASKED", true)]
    [TestCase(" unmasked", true)]
    [TestCase("write", true)]
    public void Only_the_exact_unmasked_scope_switches_the_masking_off(string? scope, bool masked)
    {
        var tokenId = Guid.NewGuid();

        var context = McpCallContext.Of(new McpCaller(tokenId, SingleRowIds.OwnerAccount, scope), McpProtocolEra.Legacy);

        McpScopes.IsMasked(scope).ShouldBe(masked);
        context.IsMasked.ShouldBe(masked);
        context.TokenId.ShouldBe(tokenId);
        context.Era.ShouldBe(McpProtocolEra.Legacy);
    }

    [Test]
    public void The_scopes_are_masked_by_default_and_only_unmasked_needs_a_confirmation()
    {
        McpScopes.All.ShouldBe([McpScopes.Masked, McpScopes.Unmasked]);
        McpScopes.NeedConfirmation.ShouldBe([McpScopes.Unmasked]);
    }
}
