// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>Migration KeptConversationRetention: it adds its one table and going back removes only that.</summary>
[TestFixture]
public class KeptConversationRetentionMigrationTests
{
    private const string MigrationBefore = "20261226215151_SharedAiSelection";
    private const string TablesSql = "SELECT tablename::text AS \"Value\" FROM pg_tables WHERE schemaname = 'public'";

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [TearDown]
    public async Task TearDown()
    {
        await using var context = TestDatabase.CreateContext();
        await context.GetService<IMigrator>().MigrateAsync();
    }

    [Test]
    public async Task Down_removes_only_the_new_table_and_up_adds_it_again()
    {
        await using var context = TestDatabase.CreateContext();
        var migrator = context.GetService<IMigrator>();
        var all = await TablesAsync(context);

        await migrator.MigrateAsync(MigrationBefore);
        var before = await TablesAsync(context);
        await migrator.MigrateAsync();

        all.Except(before).ShouldBe(["kept_conversation_retention"]);
        (await TablesAsync(context)).ShouldBe(all, ignoreOrder: true);
    }

    private static Task<List<string>> TablesAsync(AuditusDbContext context) => context.Database.SqlQueryRaw<string>(TablesSql).ToListAsync();
}
