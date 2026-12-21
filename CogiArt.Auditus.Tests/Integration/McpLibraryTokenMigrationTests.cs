// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Auditus.Api.Application.Mcp;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Repositories;
using CogiArt.Auditus.Tests.Api;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Net.Http.Headers;
using ModelContextProtocol.Client;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// Migration LibraryMcpTokens, the move of Auditus' own MCP tokens into the library's table: tokens stored in the old format (written
/// with literal token strings and their SHA-256, computed outside the code under test) keep working. Up turns the masking into the scope
/// (0 masked, 1 unmasked), keeps a revoked token revoked, revokes a token of another kind, drops the columns kind, access mode, masking and
/// OAuth grant and renames the hash index to the library's name; the call log rows still count for their token, the masked token signs in
/// on <c>POST /mcp</c> of the real application and the revoked one gets 401. Down turns the scope back into the masking and drops the
/// scope column and the library's index name. The shared test database is left on the latest migration whatever happens.
/// </summary>
[TestFixture]
[NonParallelizable]
public class McpLibraryTokenMigrationTests
{
    private const string LibraryMigrationSuffix = "_LibraryMcpTokens";

    private const string MaskedPlainKey = "auditus_mcp_BzSU0IIF2ys_ks5br96qDVNSrgkFtalaZ7_M1J5JDjs";
    private const string MaskedHash = "281bed8674d507a804b6a4dbba9240d624b50ce46fd17c52860558ea25941499";
    private const string UnmaskedHash = "7972fc7ad6322a8847ab139d077726ea70586b085096f8928c4de22038f4eaa1";
    private const string RevokedPlainKey = "auditus_mcp_vET3x1A-zucck46lDEeN56qsHMA6xaW1FOoM4e-64FI";
    private const string RevokedHash = "331be16eb51bfe2903514290b00866412e20a7fe7bfdb6901c94b2cfa63bd70b";
    private const string OtherKindHash = "cccccccccccccccccccccccccccccccccccccccccccccccccccccccccccccccc";

    private const string SwitchPath = "/api/mcp-access";
    private const string TokensPath = "/api/mcp/tokens";
    private const string ModernProtocolVersion = "2026-07-28";
    private const string NewIndexName = "ux_mcp_access_token_token_hash";
    private const string OldIndexName = "ix_mcp_access_token_token_hash";
    private const short Personal = 0;
    private const short OtherKind = 1;
    private const short ReadMode = 0;
    private const short MaskedValue = 0;
    private const short UnmaskedValue = 1;
    private const int LifetimeDays = 90;

    private static readonly Guid MaskedId = Guid.Parse("a1000000-0000-0000-0000-000000000001");
    private static readonly Guid UnmaskedId = Guid.Parse("a1000000-0000-0000-0000-000000000002");
    private static readonly Guid RevokedId = Guid.Parse("a1000000-0000-0000-0000-000000000003");
    private static readonly Guid OtherKindId = Guid.Parse("a1000000-0000-0000-0000-000000000004");

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.EndSessionsAsync();
        using var factory = new AuditusApiFactory();
        using var owner = await factory.CreateSignedInClientAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        await using var context = TestDatabase.CreateContext();
        await context.GetService<IMigrator>().MigrateAsync();
        await TestDatabase.ResetAsync();
    }

    [Test]
    public async Task Old_tokens_get_their_scope_keep_working_and_down_restores_the_masking()
    {
        var now = DateTime.UtcNow;
        var created = now.AddDays(-1);
        var revokedAt = new DateTime(created.Year, created.Month, created.Day, created.Hour, created.Minute, created.Second, DateTimeKind.Utc)
            .AddHours(1);
        string previousMigration;
        string libraryMigration;
        try
        {
            await using (var context = TestDatabase.CreateContext())
            {
                var migrations = context.Database.GetMigrations().ToList();
                libraryMigration = migrations.Single(name => name.EndsWith(LibraryMigrationSuffix, StringComparison.Ordinal));
                previousMigration = migrations[migrations.IndexOf(libraryMigration) - 1];
                var migrator = context.GetService<IMigrator>();
                await migrator.MigrateAsync(previousMigration);

                await InsertOldTokenAsync(context, MaskedId, MaskedHash, Personal, MaskedValue, created, null);
                await InsertOldTokenAsync(context, UnmaskedId, UnmaskedHash, Personal, UnmaskedValue, created, null);
                await InsertOldTokenAsync(context, RevokedId, RevokedHash, Personal, MaskedValue, created, revokedAt);
                await InsertOldTokenAsync(context, OtherKindId, OtherKindHash, OtherKind, MaskedValue, created, null);
                await context.Database.ExecuteSqlAsync(
                    $"INSERT INTO mcp_call_log (id, occurred_utc, token_id, method, outcome, protocol_era, masked, duration_ms, result_chars, tool) VALUES ({Guid.NewGuid()}, {now.AddDays(-2)}, {MaskedId}, {(short)McpCallMethod.ToolsCall}, {(short)McpCallOutcome.Ok}, {(short)McpProtocolEra.Modern}, true, 0, 0, NULL)");

                await migrator.MigrateAsync(libraryMigration);

                (await ScopeOfAsync(context, MaskedId)).ShouldBe(McpScopes.Masked);
                (await ScopeOfAsync(context, UnmaskedId)).ShouldBe(McpScopes.Unmasked);
                (await ScopeOfAsync(context, RevokedId)).ShouldBe(McpScopes.Masked);
                (await RevokedOfAsync(context, MaskedId)).ShouldBeNull();
                (await RevokedOfAsync(context, UnmaskedId)).ShouldBeNull();
                (await RevokedOfAsync(context, RevokedId)).ShouldBe(revokedAt);
                (await RevokedOfAsync(context, OtherKindId)).ShouldNotBeNull();
                (await ColumnsAsync(context, "kind", "access_mode", "masking", "oauth_grant_id")).ShouldBe(0);
                (await ColumnsAsync(context, "scope")).ShouldBe(1);
                (await IndexAsync(context, NewIndexName)).ShouldBe(1);
                (await IndexAsync(context, OldIndexName)).ShouldBe(0);
                var counts = await new AuditusMcpCallCounter(new McpCallLogRepository(context), TimeProvider.System)
                    .CountAsync([MaskedId, UnmaskedId], CancellationToken.None);
                counts[MaskedId].ShouldBe(1);
                counts[UnmaskedId].ShouldBe(0);
            }

            await ShouldWorkOnTheRealApplicationAsync();

            await using (var context = TestDatabase.CreateContext())
            {
                await context.GetService<IMigrator>().MigrateAsync(previousMigration);

                (await MaskingOfAsync(context, MaskedId)).ShouldBe(MaskedValue);
                (await MaskingOfAsync(context, UnmaskedId)).ShouldBe(UnmaskedValue);
                (await MaskingOfAsync(context, RevokedId)).ShouldBe(MaskedValue);
                (await ColumnsAsync(context, "scope")).ShouldBe(0);
                (await ColumnsAsync(context, "kind", "access_mode", "masking", "oauth_grant_id")).ShouldBe(4);
                (await IndexAsync(context, OldIndexName)).ShouldBe(1);
                (await IndexAsync(context, NewIndexName)).ShouldBe(0);
            }
        }
        finally
        {
            await using var context = TestDatabase.CreateContext();
            await context.GetService<IMigrator>().MigrateAsync();
        }
    }

    private static async Task ShouldWorkOnTheRealApplicationAsync()
    {
        using var factory = new AuditusApiFactory();
        using var owner = await factory.CreateSignedInClientAsync();
        (await owner.PutAsJsonAsync(SwitchPath, new { enabled = true })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var list = JsonDocument.Parse(await owner.GetStringAsync(TokensPath)).RootElement.EnumerateArray()
            .ToDictionary(token => token.GetProperty("id").GetGuid());
        list[MaskedId].GetProperty("callCount").GetInt32().ShouldBe(1);
        list[MaskedId].GetProperty("scope").GetString().ShouldBe(McpScopes.Masked);
        list[MaskedId].GetProperty("state").GetString().ShouldBe("Active");
        list[UnmaskedId].GetProperty("scope").GetString().ShouldBe(McpScopes.Unmasked);
        list[RevokedId].GetProperty("state").GetString().ShouldBe("Revoked");
        list[OtherKindId].GetProperty("state").GetString().ShouldBe("Revoked");

        await using (var client = await ConnectAsync(factory, MaskedPlainKey))
        {
            (await client.ListToolsAsync()).ShouldNotBeEmpty();
        }

        using var anonymous = factory.CreateClient();
        using var revoked = new HttpRequestMessage(HttpMethod.Post, "/mcp") { Content = McpPipelineTestHost.JsonBody() };
        revoked.Headers.TryAddWithoutValidation(HeaderNames.Authorization, $"Bearer {RevokedPlainKey}");
        (await anonymous.SendAsync(revoked)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    private static async Task<McpClient> ConnectAsync(AuditusApiFactory factory, string plainKey)
    {
        var http = factory.CreateClient();
        var transport = new HttpClientTransport(
            new HttpClientTransportOptions
            {
                Endpoint = new Uri(http.BaseAddress!, "/mcp"),
                TransportMode = HttpTransportMode.StreamableHttp,
                AdditionalHeaders = new Dictionary<string, string> { [HeaderNames.Authorization] = $"Bearer {plainKey}" },
            },
            http,
            ownsHttpClient: true);
        return await McpClient.CreateAsync(transport, new McpClientOptions { ProtocolVersion = ModernProtocolVersion });
    }

    private static Task<int> InsertOldTokenAsync(
        DbContext context, Guid id, string hash, short kind, short masking, DateTime created, DateTime? revoked) =>
        context.Database.ExecuteSqlAsync(
            $"INSERT INTO mcp_access_token (id, owner_id, label, token_hash, display_suffix, kind, access_mode, masking, created_utc, expires_utc, last_used_utc, revoked_utc, oauth_grant_id) VALUES ({id}, {SingleRowIds.OwnerAccount}, {"migration test"}, {hash}, {hash[^4..]}, {kind}, {ReadMode}, {masking}, {created}, {created.AddDays(LifetimeDays)}, NULL, {revoked}, NULL)");

    private static Task<string?> ScopeOfAsync(DbContext context, Guid id) =>
        context.Database.SqlQuery<string?>($"SELECT scope AS \"Value\" FROM mcp_access_token WHERE id = {id}").SingleAsync();

    private static Task<DateTime?> RevokedOfAsync(DbContext context, Guid id) =>
        context.Database.SqlQuery<DateTime?>($"SELECT revoked_utc AS \"Value\" FROM mcp_access_token WHERE id = {id}").SingleAsync();

    private static Task<short> MaskingOfAsync(DbContext context, Guid id) =>
        context.Database.SqlQuery<short>($"SELECT masking AS \"Value\" FROM mcp_access_token WHERE id = {id}").SingleAsync();

    private static Task<int> ColumnsAsync(DbContext context, params string[] names) =>
        context.Database.SqlQuery<int>(
            $"SELECT count(*)::int AS \"Value\" FROM information_schema.columns WHERE table_name = 'mcp_access_token' AND column_name = ANY({names})")
            .SingleAsync();

    private static Task<int> IndexAsync(DbContext context, string name) =>
        context.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM pg_indexes WHERE indexname = {name}").SingleAsync();
}
