// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// Migration QwenTokenPlanPreset: the stored Qwen Cloud provider moves to the Token Plan address only while it still has the former
/// pay-as-you-go preset address; an address the owner entered stays, the key stays, and going back changes nothing.
/// </summary>
[TestFixture]
public class QwenTokenPlanMigrationTests
{
    private const string MigrationBeforeTheMove = "20261216210024_VaultDeviceExtensionVersion";
    private const string FormerUrl = "https://ap-southeast-1.maas.qwencloudapi.com/compatible-mode/v1/";
    private const string TokenPlanUrl = "https://token-plan.maas.qwencloudapi.com/compatible-mode/v1/";
    private const string CustomUrl = "https://dashscope-intl.aliyuncs.com/compatible-mode/v1/";
    private const string ProtectedKey = "protected-key-kept";
    private const string InsertQwen =
        "INSERT INTO llm_provider_setting (id, provider_id, provider_name, protected_api_key, base_url, api_version, requires_api_key, is_enabled, priority) " +
        "VALUES (gen_random_uuid(), 'qwen', 'Qwen Cloud', {0}, {1}, 'v1', true, true, 50)";
    private const string SelectUrl = "SELECT base_url AS \"Value\" FROM llm_provider_setting WHERE provider_id = 'qwen'";
    private const string SelectKey = "SELECT protected_api_key AS \"Value\" FROM llm_provider_setting WHERE provider_id = 'qwen'";

    [SetUp]
    public async Task SetUp() => await TestDatabase.ResetAsync();

    [TearDown]
    public async Task TearDown()
    {
        await using var context = TestDatabase.CreateContext();
        await context.GetService<IMigrator>().MigrateAsync();
        await TestDatabase.ResetAsync();
    }

    [Test]
    public async Task The_former_preset_address_becomes_the_token_plan_address_and_the_key_stays()
    {
        await using var context = await MigrateFromAsync(FormerUrl);

        (await ReadAsync(context, SelectUrl)).ShouldBe(TokenPlanUrl);
        (await ReadAsync(context, SelectKey)).ShouldBe(ProtectedKey);
    }

    [Test]
    public async Task An_address_the_owner_entered_stays()
    {
        await using var context = await MigrateFromAsync(CustomUrl);

        (await ReadAsync(context, SelectUrl)).ShouldBe(CustomUrl);
    }

    [Test]
    public async Task Going_back_changes_nothing()
    {
        await using var context = await MigrateFromAsync(FormerUrl);

        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeTheMove);

        (await ReadAsync(context, SelectUrl)).ShouldBe(TokenPlanUrl);
    }

    private static async Task<DbContext> MigrateFromAsync(string storedUrl)
    {
        var context = TestDatabase.CreateContext();
        var migrator = context.GetService<IMigrator>();
        await migrator.MigrateAsync(MigrationBeforeTheMove);
        await context.Database.ExecuteSqlRawAsync(InsertQwen, ProtectedKey, storedUrl);
        await migrator.MigrateAsync();
        return context;
    }

    private static async Task<string> ReadAsync(DbContext context, string sql) =>
        (await context.Database.SqlQueryRaw<string>(sql).ToListAsync()).Single();
}
