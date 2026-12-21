// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// The database keeps the channel plugin invariants of migration ChannelPlugins with plain SQL: kind 9 goes only with sign-in kind 9, a
/// plugin row has a valid plugin id, its settings JSON (at most 2,000 characters), a keyed external id and a protected secret, every
/// other row has neither plugin column, one account per plugin and keyed channel user, a plugin with accounts cannot be deleted,
/// a plugin row has valid values, and a plugin state lives only on a PluginState cursor.
/// </summary>
[TestFixture]
public class ChannelPluginSchemaTests
{
    private const string CheckViolation = "23514";
    private const string UniqueViolation = "23505";
    private const string ForeignKeyViolation = "23503";
    private const string RestrictViolation = "23001";
    private const string PluginId = "hacker-news";
    private const string OtherPluginId = "github";
    private const string KeyedId = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
    private const string OtherKeyedId = "ABCDEFGHIJKLMNOPQRSTUVWXY2";
    private const string Sha = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    private static readonly string KindPairRefused = $"{CheckViolation}/{SourceAccountCheckConstraints.KindPairName}";
    private static readonly string ColumnsRefused = $"{CheckViolation}/{SourceAccountCheckConstraints.PluginColumnsName}";
    private static readonly string SameAccountRefused = $"{UniqueViolation}/{SourceAccountCheckConstraints.PluginUserIndexName}";
    private static readonly string PluginValuesRefused = $"{CheckViolation}/{ChannelPluginTables.ValuesName}";
    private static readonly string PluginUnknown = $"{ForeignKeyViolation}/{ChannelPluginTables.AccountForeignKeyName}";
    // The key is ON DELETE RESTRICT on every server: PostgreSQL 18 and later report its violation as 23001, older ones as 23503.
    private static readonly string[] PluginInUse =
    [
        $"{RestrictViolation}/{ChannelPluginTables.AccountForeignKeyName}",
        $"{ForeignKeyViolation}/{ChannelPluginTables.AccountForeignKeyName}",
    ];
    private static readonly string StateRefused = $"{CheckViolation}/{ChannelPluginTables.CursorStateOnlyPluginRowName}";

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await ExecuteAsync(InsertPlugin(PluginId));
        await ExecuteAsync(InsertPlugin(OtherPluginId));
    }

    [Test]
    public async Task The_pair_constraint_admits_9_with_9_and_nothing_else_of_kind_9()
    {
        await ExecuteAsync(Insert(Guid.NewGuid(), Row()));

        (await CountAsync("SELECT count(*)::int AS \"Value\" FROM source_account")).ShouldBe(1);
        (await FailureOfAsync(Insert(Guid.NewGuid(), With(Row(), "auth_kind", ((int)SourceAuthKind.Password).ToString()))))
            .ShouldBe(KindPairRefused);
        (await FailureOfAsync(Insert(Guid.NewGuid(), With(Row(), "auth_kind", ((int)SourceAuthKind.PublicProfile).ToString()))))
            .ShouldBe(KindPairRefused);
        (await FailureOfAsync(Insert(Guid.NewGuid(), With(Row(), "kind", ((int)SourceKind.Misskey).ToString())))).ShouldBe(KindPairRefused);
    }

    [TestCase("plugin_id", "NULL")]
    [TestCase("plugin_id", "''")]
    [TestCase("plugin_id", "'Hacker-News'")]
    [TestCase("plugin_settings", "NULL")]
    [TestCase("plugin_user_id", "NULL")]
    [TestCase("plugin_user_id", "''")]
    [TestCase("external_user_id", "NULL")]
    [TestCase("external_user_id", "'abcdefghijklmnopqrstuvwxyz'")]
    [TestCase("external_user_id", "'ABCDEFGHIJKLMNOPQRSTUVWXY'")]
    [TestCase("external_user_id", "'ABCDEFGHIJKLMNOPQRSTUVWXY1'")]
    [TestCase("protected_secret", "''")]
    public async Task A_plugin_row_without_plugin_id_settings_keyed_id_or_secret_is_refused(string column, string value) =>
        (await FailureOfAsync(Insert(Guid.NewGuid(), With(Row(), column, value)))).ShouldBe(ColumnsRefused);

    [Test]
    public async Task Settings_of_2000_characters_are_accepted_and_one_more_is_refused()
    {
        await ExecuteAsync(Insert(Guid.NewGuid(), With(Row(), "plugin_settings", $"'{new string('x', 2000)}'")));

        (await FailureOfAsync(Insert(Guid.NewGuid(), With(With(Row(), "plugin_settings", $"'{new string('x', 2001)}'"), "external_user_id", $"'{OtherKeyedId}'"))))
            .ShouldNotBeNull();
    }

    [TestCase("plugin_id", "'hacker-news'")]
    [TestCase("plugin_settings", "'{{}}'")]
    [TestCase("plugin_user_id", "'u1'")]
    public async Task Another_kind_never_carries_a_plugin_column(string column, string value) =>
        (await FailureOfAsync(Insert(Guid.NewGuid(), With(MastodonRow(), column, value)))).ShouldBe(ColumnsRefused);

    [Test]
    public async Task One_account_per_plugin_and_keyed_user_but_the_same_user_on_another_plugin_is_another_account()
    {
        await ExecuteAsync(Insert(Guid.NewGuid(), Row()));

        (await FailureOfAsync(Insert(Guid.NewGuid(), Row()))).ShouldBe(SameAccountRefused);
        await ExecuteAsync(Insert(Guid.NewGuid(), With(Row(), "plugin_id", $"'{OtherPluginId}'")));
        await ExecuteAsync(Insert(Guid.NewGuid(), With(Row(), "external_user_id", $"'{OtherKeyedId}'")));

        (await CountAsync("SELECT count(*)::int AS \"Value\" FROM source_account")).ShouldBe(3);
    }

    [Test]
    public async Task An_account_of_a_plugin_that_is_not_installed_is_refused() =>
        (await FailureOfAsync(Insert(Guid.NewGuid(), With(Row(), "plugin_id", "'not-installed'")))).ShouldBe(PluginUnknown);

    [Test]
    public async Task A_plugin_with_accounts_cannot_be_deleted_and_one_without_can()
    {
        await ExecuteAsync(Insert(Guid.NewGuid(), Row()));

        (await FailureOfAsync($"DELETE FROM channel_plugin WHERE id = '{PluginId}'")).ShouldBeOneOf(PluginInUse);
        await ExecuteAsync($"DELETE FROM channel_plugin WHERE id = '{OtherPluginId}'");

        (await CountAsync("SELECT count(*)::int AS \"Value\" FROM channel_plugin")).ShouldBe(1);
    }

    [TestCase("id", "'Bad'")]
    [TestCase("id", "'ab'")]
    [TestCase("version", "'1.0'")]
    [TestCase("version", "'v1.0.0'")]
    [TestCase("name", "'  '")]
    [TestCase("sha256", "'ABC'")]
    [TestCase("package", "''::bytea")]
    public async Task A_plugin_row_with_an_invalid_value_is_refused(string column, string value)
    {
        var values = PluginValues("third-plugin");
        values[column] = value;

        (await FailureOfAsync(InsertPlugin(values))).ShouldBe(PluginValuesRefused);
    }

    [Test]
    public async Task A_plugin_state_is_stored_only_on_a_plugin_state_cursor()
    {
        var account = Guid.NewGuid();
        await ExecuteAsync(Insert(account, Row()));

        await ExecuteAsync(InsertCursor(account, ChatCursorKind.PluginState, "'s1'"));
        (await FailureOfAsync(InsertCursor(account, ChatCursorKind.NotificationList, "'s2'"))).ShouldBe(StateRefused);
        await ExecuteAsync(InsertCursor(account, ChatCursorKind.NotificationList, "NULL"));

        (await FailureOfAsync(InsertCursor(account, ChatCursorKind.PluginState, "'s3'"))).ShouldNotBeNull();
    }

    [TestCase(SourceProcessingMode.Distill)]
    [TestCase(SourceProcessingMode.NotifyOnly)]
    public async Task A_plugin_row_has_no_mode_check(SourceProcessingMode mode)
    {
        await ExecuteAsync(Insert(Guid.NewGuid(), With(Row(), "processing_mode", ((int)mode).ToString())));

        (await CountAsync("SELECT count(*)::int AS \"Value\" FROM source_account")).ShouldBe(1);
    }

    private static Dictionary<string, string> Row() => new()
    {
        ["kind"] = ((int)SourceKind.Plugin).ToString(),
        ["auth_kind"] = ((int)SourceAuthKind.PluginCredential).ToString(),
        ["host"] = "''",
        ["port"] = "0",
        ["use_ssl"] = "true",
        ["external_user_id"] = $"'{KeyedId}'",
        ["protected_secret"] = "'p'",
        ["plugin_id"] = $"'{PluginId}'",
        ["plugin_settings"] = "'{{}}'",
        ["plugin_user_id"] = "'u1'",
        ["processing_mode"] = ((int)SourceProcessingMode.NotifyOnly).ToString(),
    };

    private static Dictionary<string, string> MastodonRow() => new()
    {
        ["kind"] = ((int)SourceKind.Mastodon).ToString(),
        ["auth_kind"] = ((int)SourceAuthKind.MastodonToken).ToString(),
        ["host"] = "'mastodon.example'",
        ["port"] = "443",
        ["use_ssl"] = "true",
        ["external_user_id"] = "'4711'",
        ["protected_secret"] = "'p'",
        ["processing_mode"] = ((int)SourceProcessingMode.Distill).ToString(),
    };

    private static Dictionary<string, string> With(Dictionary<string, string> row, string column, string value)
    {
        row[column] = value;
        return row;
    }

    private static Dictionary<string, string> PluginValues(string id) => new()
    {
        ["id"] = $"'{id}'",
        ["version"] = "'1.0.0'",
        ["name"] = "'Plugin name'",
        ["package"] = "'\\x504b'::bytea",
        ["sha256"] = $"'{Sha}'",
        ["is_signed"] = "false",
        ["is_enabled"] = "true",
        ["installed_utc"] = "now()",
        ["updated_utc"] = "now()",
    };

    private static string InsertPlugin(string id) => InsertPlugin(PluginValues(id));

    private static string InsertPlugin(Dictionary<string, string> values) =>
        $"INSERT INTO channel_plugin ({string.Join(", ", values.Keys)}) VALUES ({string.Join(", ", values.Values)})";

    private static string Insert(Guid id, Dictionary<string, string> row) =>
        "INSERT INTO source_account (id, display_name, user_name, folder, is_enabled, created_utc, " +
        $"{string.Join(", ", row.Keys)}) VALUES ('{id}', 'P', 'owner', '', true, now(), {string.Join(", ", row.Values)})";

    private static string InsertCursor(Guid account, ChatCursorKind kind, string state) =>
        "INSERT INTO chat_cursor (id, source_account_id, cursor_kind, conversation_id, thread_ts, conversation_label, plugin_state) " +
        $"VALUES ('{Guid.NewGuid()}', '{account}', {(int)kind}, '', '', '', {state})";

    private static async Task ExecuteAsync(string sql)
    {
        await using var context = TestDatabase.CreateContext();
        await context.Database.ExecuteSqlRawAsync(sql);
    }

    private static async Task<int> CountAsync(string sql)
    {
        await using var context = TestDatabase.CreateContext();
        return await context.Database.SqlQueryRaw<int>(sql).SingleAsync();
    }

    private static async Task<string?> FailureOfAsync(string sql)
    {
        try
        {
            await ExecuteAsync(sql);
            return null;
        }
        catch (PostgresException exception)
        {
            return $"{exception.SqlState}/{exception.ConstraintName}";
        }
    }
}
