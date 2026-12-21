// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Mcp.Auth;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Application.Mcp;

/// <summary>
/// What a call needs to know about the token that makes it: its id, whether its results are masked and which protocol era the request
/// belongs to. Only a token with the scope <see cref="McpScopes.Unmasked"/> is not masked; every other scope, none included, masks.
/// </summary>
/// <param name="TokenId">The id of the token row</param>
/// <param name="IsMasked">True when the token's results are pseudonymised</param>
/// <param name="Era">The protocol era of the request</param>
public sealed record McpCallContext(Guid TokenId, bool IsMasked, McpProtocolEra Era)
{
    /// <param name="caller">The signed-in token as the library reads it</param>
    /// <param name="era">The protocol era of the request</param>
    public static McpCallContext Of(McpCaller caller, McpProtocolEra era) => new(caller.TokenId, McpScopes.IsMasked(caller.Scope), era);
}
