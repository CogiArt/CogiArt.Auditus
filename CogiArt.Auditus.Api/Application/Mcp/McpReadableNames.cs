// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Services.Assistant.Pseudonymization;
using CogiArt.Common.Api.Mcp.Tokens;

namespace CogiArt.Auditus.Api.Application.Mcp;

/// <summary>
/// The values that go beside a masked result, token by token, so that Ratio can show the owner who is meant. They go only to the token
/// root issued for Ratio, on an installation that serves programs on the same server, only for the kinds of
/// <see cref="McpDefaults.ReadableKinds"/> and only for the tokens the call itself wrote. An eligible call answers a list even when it
/// is empty; every other call answers null. A token whose value is not handed over, because it holds another kind of value or is beyond
/// <see cref="McpDefaults.MaxReadableNames"/>, comes with an empty value, so the receiver drops what it held for that token.
/// </summary>
/// <param name="sameMachine">Whether this installation serves programs on the same server</param>
/// <param name="tokens">Says which token was issued for Ratio</param>
public sealed class McpReadableNames(McpSameMachineAccess sameMachine, IMcpTokenRepository tokens)
{
    /// <param name="context">The token that calls</param>
    /// <param name="session">The session that masked the result</param>
    public async Task<JsonObject?> OfAsync(McpCallContext context, IPseudonymSession session, CancellationToken cancellationToken)
    {
        if (!sameMachine.IsOn || !context.IsMasked
            || (await tokens.FindIssuedForAsync(McpDefaults.RatioApp, cancellationToken))?.Id != context.TokenId)
        {
            return null;
        }

        var names = new JsonObject();
        var given = 0;
        foreach (var (token, value) in session.ValuesWritten(McpDefaults.ReadableKinds))
        {
            var isGiven = value.Length > 0 && given < McpDefaults.MaxReadableNames;
            names[token] = isGiven ? value : string.Empty;
            given += isGiven ? 1 : 0;
        }

        return names;
    }
}
