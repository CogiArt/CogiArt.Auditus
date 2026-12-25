// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Auditus.Tests.Api;
using CogiArt.Auditus.Tests.Architecture;
using CogiArt.Common.Api.AppLink.Linked;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// The question of <c>deploy/install-release.sh</c> on the real database: it counts the valid tokens issued for another app and the valid
/// connections root paired, each on its own, nothing else, and a database without a table or a column has none.
/// </summary>
[TestFixture]
public class AppAccessReleaseSwitchTests
{
    private const string NoAccess = "0 0";
    private const string TokenColumns = "id uuid, issued_for text, revoked_utc timestamptz, expires_utc timestamptz";
    private const string ClientColumns = "id uuid, paired_by_root boolean, state text, code_expires_utc timestamptz";

    [TestCase("'ratio', NULL, now() + interval '1 day'", 1)]
    [TestCase("'ratio', now(), now() + interval '1 day'", 0)]
    [TestCase("'ratio', NULL, now() - interval '1 day'", 0)]
    [TestCase("NULL, NULL, now() + interval '1 day'", 0)]
    public Task A_token_counts_while_it_is_valid_and_issued_for_an_app(string values, int expected) =>
        ShouldCountAsync($"{expected} 0", "INSERT INTO public.mcp_access_token VALUES (gen_random_uuid(), " + values + ")");

    [TestCase("true, 'Active', NULL", 1)]
    [TestCase("true, 'Waiting', now() + interval '5 minutes'", 1)]
    [TestCase("true, 'Waiting', now() - interval '5 minutes'", 0)]
    [TestCase("true, 'Revoked', NULL", 0)]
    [TestCase("false, 'Active', NULL", 0)]
    public Task A_connection_counts_while_it_is_valid_and_paired_by_root(string values, int expected) =>
        ShouldCountAsync($"0 {expected}", "INSERT INTO public.app_link_client VALUES (gen_random_uuid(), " + values + ")");

    [TestCase("ALTER TABLE public.mcp_access_token DROP COLUMN issued_for")]
    [TestCase("ALTER TABLE public.app_link_client DROP COLUMN paired_by_root")]
    [TestCase("DROP TABLE public.mcp_access_token")]
    [TestCase("DROP TABLE public.app_link_client")]
    public Task A_database_without_a_table_or_a_column_has_none(string change) => ShouldCountAsync(NoAccess, change);

    [Test]
    public async Task The_own_connection_to_another_app_does_not_count_while_the_own_door_is_open()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        try
        {
            var now = DateTime.UtcNow;
            await using var context = TestDatabase.CreateContext();
            context.OwnerAccounts.Add(
                new OwnerAccount { Id = SingleRowIds.OwnerAccount, PasswordHash = "stored-hash", CreatedUtc = now, PasswordChangedUtc = now });
            await context.SaveChangesAsync();
            await HouseSignInRows.SeedAsync(await ActingSession.SeedAsync(now), now);
            OwnDoor.IsOpen(await context.OwnerAccounts.SingleAsync()).ShouldBeTrue();
            (await context.Set<AppLinkSource>().CountAsync()).ShouldBe(1);

            (await AskAsync(context)).ShouldBe(NoAccess);
        }
        finally
        {
            await TestDatabase.RemoveOwnerAsync();
            await TestDatabase.ResetAsync();
        }
    }

    // Tables of the same names with only the columns of the question, inside a transaction that is rolled back.
    private static async Task ShouldCountAsync(string expected, string change)
    {
        var tables =
            "ALTER TABLE public.mcp_access_token RENAME TO mcp_access_token_away; ALTER TABLE public.app_link_client RENAME TO app_link_client_away; "
            + $"CREATE TABLE public.mcp_access_token ({TokenColumns}); CREATE TABLE public.app_link_client ({ClientColumns}); " + change;
        await using var context = TestDatabase.CreateContext();
        await using var transaction = await context.Database.BeginTransactionAsync();
        await context.Database.ExecuteSqlRawAsync(tables);

        (await AskAsync(context)).ShouldBe(expected);
        await transaction.RollbackAsync();
    }

    private static async Task<string?> AskAsync(AuditusDbContext context)
    {
        await context.Database.OpenConnectionAsync();
        await using var command = context.Database.GetDbConnection().CreateCommand();
        command.CommandText = InstallReleaseScript.AppAccessSql();
        return (string?)await command.ExecuteScalarAsync();
    }
}
