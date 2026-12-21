// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Mcp;
using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Tests.Integration;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// Writes MCP access tokens straight into the library's table <c>mcp_access_token</c> of the test database, so a test gets a working token
/// without the owner routes: the token string comes from the library's generator with Auditus' prefix, only its hash is stored, the owner
/// is the installation's single owner (who must exist, the table has a foreign key to it) and the default lifetime is the library's.
/// </summary>
internal sealed class McpTestTokenStore
{
    private const string Label = "pipeline test";

    /// <param name="createdUtc">When the token was made</param>
    /// <param name="scope">Its scope; masked unless the test says otherwise</param>
    /// <param name="revokedUtc">When it was revoked; null when not</param>
    /// <param name="expiresUtc">When it expires; by default the library's lifetime after its creation</param>
    internal async Task<(string PlainKey, McpAccessToken Token)> AddAsync(
        DateTime createdUtc, string? scope = McpScopes.Masked, DateTime? revokedUtc = null, DateTime? expiresUtc = null)
    {
        var generated = McpTokenGenerator.Generate(McpDefaults.TokenPrefix);
        var token = new McpAccessToken
        {
            Id = Guid.NewGuid(),
            OwnerId = SingleRowIds.OwnerAccount,
            Label = Label,
            TokenHash = generated.Hash,
            DisplaySuffix = generated.DisplaySuffix,
            Scope = scope,
            CreatedUtc = createdUtc,
            ExpiresUtc = expiresUtc ?? createdUtc.AddDays(KcMcpOptions.DefaultTokenLifetimeDays),
            RevokedUtc = revokedUtc,
        };
        await using var context = TestDatabase.CreateContext();
        context.Set<McpAccessToken>().Add(token);
        await context.SaveChangesAsync();
        return (generated.PlainKey, token);
    }

    /// <param name="id">The token's id</param>
    internal async Task<DateTime?> LastUsedOfAsync(Guid id)
    {
        await using var context = TestDatabase.CreateContext();
        return (await context.Set<McpAccessToken>().AsNoTracking().SingleAsync(token => token.Id == id)).LastUsedUtc;
    }

    /// <param name="id">The token's id</param>
    /// <param name="nowUtc">The moment of the revocation</param>
    internal async Task RevokeAsync(Guid id, DateTime nowUtc)
    {
        await using var context = TestDatabase.CreateContext();
        await context.Set<McpAccessToken>().Where(token => token.Id == id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(token => token.RevokedUtc, nowUtc));
    }
}
