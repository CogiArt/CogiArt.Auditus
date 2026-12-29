// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// The database of the integration tests (<c>auditus_test</c> only; the guard refuses any other name). A reset migrates it once per run,
/// takes away the refusing trigger of <see cref="UsageTableRefusal"/> in case a killed run left it behind, and empties the tables.
/// </summary>
internal static class TestDatabase
{
    private const string ConnectionVariable = "AUDITUS_TEST_DB";
    private const string LocalDefault =
        "Host=localhost;Port=5434;Database=auditus_test;Username=postgres;Password=admin";

    private const int MaxColumnSlotsBeforeRecreate = 1000;
    private const string ReadOnlyOption = "-c default_transaction_read_only=on";
    private const int UnusedPort = 1;

    private static bool _migrated;

    internal static string ConnectionString =>
        TestDatabaseGuard.Require(Environment.GetEnvironmentVariable(ConnectionVariable) ?? LocalDefault);

    /// <summary>The test database as a configuration argument of a command line entry point of the API.</summary>
    internal static string ConnectionKey => $"ConnectionStrings:{AuditusDatabaseSetup.ConnectionStringName}";

    internal static string ConnectionArgument => $"--{ConnectionKey}={ConnectionString}";

    internal static DbContextOptionsBuilder<AuditusDbContext> CreateOptionsBuilder() =>
        Configure(new DbContextOptionsBuilder<AuditusDbContext>());

    internal static TBuilder Configure<TBuilder>(TBuilder builder) where TBuilder : DbContextOptionsBuilder
    {
        builder.UseNpgsql(ConnectionString).UseSnakeCaseNamingConvention();
        return builder;
    }

    internal static AuditusDbContext CreateContext() => new(CreateOptionsBuilder().Options);

    /// <summary>A context on the test database whose commands cannot write.</summary>
    internal static AuditusDbContext CreateReadOnlyContext() => CreateContext(connection => connection.Options = ReadOnlyOption);

    /// <summary>A context that reaches no database server.</summary>
    internal static AuditusDbContext CreateUnreachableContext() => CreateContext(connection => connection.Port = UnusedPort);

    private static AuditusDbContext CreateContext(Action<NpgsqlConnectionStringBuilder> change)
    {
        var connection = new NpgsqlConnectionStringBuilder(ConnectionString) { Pooling = false };
        change(connection);
        return new AuditusDbContext(new DbContextOptionsBuilder<AuditusDbContext>()
            .UseNpgsql(connection.ConnectionString).UseSnakeCaseNamingConvention().Options);
    }

    internal static async Task ResetAsync()
    {
        await using var context = CreateContext();
        await EnsureMigratedAsync(context);
        await UsageTableRefusal.AcceptWritesAsync();

        await context.Database.ExecuteSqlRawAsync(
            "TRUNCATE assistant_message, assistant_action_log, chat_cursor, message_note,message_ref, source_account, llm_usage_day, llm_model_sync_log, llm_model_setting, llm_provider_setting, app_link_client, app_link_source, app_sign_in_session, app_sign_in_link_mark, app_sign_in_sign_off, app_sign_in_own_sign_out, emergency_link, mcp_app_token_event, auditus_setting, briefing_mark, linked_device_key, profile_picture, speech_setting, speech_glossary_entry, sender_block_rule, approved_private_destination, owner_notification_event, owner_notification_setting, owner_security_notice, mcp_call_log, mcp_access_token, mcp_setting, sign_in_event, auth_throttle, owner_recovery_code, pending_security_change, sign_in_cancel_notice, channel_setup_choice, channel_setup_guide, microsoft_sign_in_setting, vault_entry, vault_device, channel_vault, setup_fallback_use, start_greeting_day_mark, owner_preference, channel_plugin, owner_move_used, shared_ai_selection, kept_conversation_retention CASCADE");
        await context.Database.ExecuteSqlRawAsync(ClearSecondFactorSql);
    }

    /// <summary>
    /// Deletes every owner session and every counter of the sign-in brake, and removes the owner's authenticator and recovery codes, so a
    /// test starts with no session, no lock and a sign-in by password: the owner and the brake stay across fixtures, the limit of active
    /// sessions counts them all, a lock stored by another factory (also one on another clock, which may look days long here) or by an
    /// earlier run would refuse this test's sign-in, and an authenticator set up by another factory is encrypted with that factory's
    /// temporary key ring and would make every password sign-in of this one ask for a code.
    /// </summary>
    internal static async Task EndSessionsAsync()
    {
        await using var context = CreateContext();
        await EnsureMigratedAsync(context);
        await context.Database.ExecuteSqlRawAsync("DELETE FROM owner_session; DELETE FROM auth_throttle; " + ClearSecondFactorSql);
    }

    /// <summary>Removes the owner's authenticator and recovery codes (see <see cref="EndSessionsAsync"/>).</summary>
    internal static async Task ClearSecondFactorAsync()
    {
        await using var context = CreateContext();
        await EnsureMigratedAsync(context);
        await context.Database.ExecuteSqlRawAsync(ClearSecondFactorSql);
    }

    private const string ClearSecondFactorSql =
        "DELETE FROM owner_recovery_code; UPDATE owner_account SET protected_totp_secret = NULL, totp_last_step = NULL, totp_enrolled_utc = NULL";

    /// <summary>
    /// Removes the owner (with its sessions) and every counter of the sign-in brake, so the failures a test provoked never lock the
    /// sign-in of the next fixture.
    /// </summary>
    internal static async Task RemoveOwnerAsync()
    {
        await using var context = CreateContext();
        await EnsureMigratedAsync(context);
        await context.Database.ExecuteSqlRawAsync("DELETE FROM owner_account; DELETE FROM auth_throttle");
    }

    private static async Task EnsureMigratedAsync(AuditusDbContext context)
    {
        if (!_migrated)
        {
            await RecreateWhenColumnSlotsRunOutAsync(context);
            await context.Database.MigrateAsync();
            _migrated = true;
        }
    }

    private static async Task RecreateWhenColumnSlotsRunOutAsync(AuditusDbContext context)
    {
        var used = await context.Database.SqlQueryRaw<int>(
                "SELECT coalesce(max(a.attnum), 0)::int AS \"Value\" FROM pg_attribute a JOIN pg_class c ON c.oid = a.attrelid " +
                "JOIN pg_namespace n ON n.oid = c.relnamespace WHERE n.nspname = 'public' AND c.relkind = 'r'")
            .SingleAsync();
        if (used > MaxColumnSlotsBeforeRecreate)
        {
            await context.Database.ExecuteSqlRawAsync("DROP SCHEMA public CASCADE; CREATE SCHEMA public;");
        }
    }
}