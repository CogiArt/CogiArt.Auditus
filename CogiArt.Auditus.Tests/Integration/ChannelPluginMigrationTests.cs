// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// Migration ChannelPlugins: going back removes the plugin accounts with their references, notes and cursors, keeps every other row,
/// restores the old pair constraint exactly and drops the plugin table and columns; going up again admits plugin rows. The model snapshot
/// carries no change that a migration does not.
/// </summary>
[TestFixture]
public class ChannelPluginMigrationTests
{
    private const string MigrationBeforePlugins = "20261215103858_VaultDeviceFirefoxOrigin";
    private const string MailAccountId = "c1c1c1c1-c1c1-c1c1-c1c1-c1c1c1c1c1c1";
    private const string PluginId = "hacker-news";

    private static readonly DateTime Now = new(2026, 12, 15, 8, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public async Task SetUp() => await TestDatabase.ResetAsync();

    [TearDown]
    public async Task TearDown()
    {
        await using var context = TestDatabase.CreateContext();
        await context.GetService<IMigrator>().MigrateAsync();
    }

    [Test]
    public async Task Down_restores_the_pair_constraint_exactly()
    {
        await using var context = TestDatabase.CreateContext();
        var migrator = context.GetService<IMigrator>();
        await migrator.MigrateAsync(MigrationBeforePlugins);
        var before = await PairConstraintAsync(context);

        await migrator.MigrateAsync();
        (await PairConstraintAsync(context)).ShouldNotBe(before);
        await migrator.MigrateAsync(MigrationBeforePlugins);

        (await PairConstraintAsync(context)).ShouldBe(before);
    }

    [Test]
    public async Task Down_removes_plugin_accounts_with_references_notes_and_cursors_and_up_admits_them_again()
    {
        await using var context = TestDatabase.CreateContext();
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO source_account (id, kind, auth_kind, display_name, host, port, use_ssl, user_name, protected_secret, folder, is_enabled, created_utc) " +
            $"VALUES ('{MailAccountId}', {(int)SourceKind.Imap}, {(int)SourceAuthKind.Password}, 'M', 'imap.example.org', 993, true, 'm@example.org', 'p', 'INBOX', true, now())");
        await InsertPluginAccountAsync(context);

        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforePlugins);

        (await context.Database.SqlQueryRaw<Guid>("SELECT id AS \"Value\" FROM source_account").ToListAsync()).ShouldBe([Guid.Parse(MailAccountId)]);
        (await Count(context, "SELECT count(*)::int AS \"Value\" FROM message_ref")).ShouldBe(0);
        (await Count(context, "SELECT count(*)::int AS \"Value\" FROM message_note")).ShouldBe(0);
        (await Count(context, "SELECT count(*)::int AS \"Value\" FROM chat_cursor")).ShouldBe(0);
        (await Count(context, "SELECT count(*)::int AS \"Value\" FROM pg_tables WHERE tablename = 'channel_plugin'")).ShouldBe(0);
        (await Count(context, "SELECT count(*)::int AS \"Value\" FROM information_schema.columns WHERE column_name IN ('plugin_id', 'plugin_settings', 'plugin_user_id', 'plugin_state', 'open_link', 'host_field_key')")).ShouldBe(0);

        await context.GetService<IMigrator>().MigrateAsync();

        context.ChangeTracker.Clear();
        await InsertPluginAccountAsync(context);
        (await Count(context, "SELECT count(*)::int AS \"Value\" FROM source_account WHERE kind = 9")).ShouldBe(1);
    }

    [Test]
    public async Task The_model_snapshot_matches_the_model()
    {
        await using var context = TestDatabase.CreateContext();

        context.Database.HasPendingModelChanges().ShouldBeFalse();
    }

    private static Task<int> Count(DbContext context, string sql) => context.Database.SqlQueryRaw<int>(sql).SingleAsync();

    private static Task<string> PairConstraintAsync(DbContext context) =>
        context.Database.SqlQueryRaw<string>(
            "SELECT pg_get_constraintdef(oid) AS \"Value\" FROM pg_constraint WHERE conname = 'ck_source_account_kind_auth_kind'").SingleAsync();

    private static async Task InsertPluginAccountAsync(AuditusDbContext context)
    {
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Plugin, AuthKind = SourceAuthKind.PluginCredential, DisplayName = "Anna",
            UserName = "anna", ProtectedSecret = "p", IsEnabled = true, CreatedUtc = Now, ExternalUserId = "ABCDEFGHIJKLMNOPQRSTUVWXYZ",
            PluginId = PluginId, PluginSettings = "{}", PluginUserId = "u1", ProcessingMode = SourceProcessingMode.NotifyOnly,
        };
        var reference = new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = account.Id, ExternalId = "item-1", Platform = MessagePlatform.Plugin, SenderName = "bob",
            Subject = string.Empty, ReceivedUtc = Now, State = ProcessingState.Distilled, CreatedUtc = Now, ChatContext = ChatContext.Reply,
            ExcludedFromAi = true,
        };
        context.ChannelPlugins.Add(new ChannelPlugin
        {
            Id = PluginId, Version = "1.0.0", Name = "Hacker News", Package = [1], IsEnabled = true, InstalledUtc = Now, UpdatedUtc = Now,
            Sha256 = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef",
        });
        context.SourceAccounts.Add(account);
        context.MessageRefs.Add(reference);
        context.MessageNotes.Add(new MessageNote
        {
            Id = Guid.NewGuid(), MessageRefId = reference.Id, Topic = "Reply", Gist = "Gist", Importance = 3, Reason = "Reason",
            Language = "en", Kind = NoteKind.Notification, CreatedUtc = Now, ExpiresUtc = Now.AddDays(90),
        });
        context.ChatCursors.Add(new ChatCursor
        {
            Id = Guid.NewGuid(), SourceAccountId = account.Id, CursorKind = ChatCursorKind.PluginState, ConversationId = string.Empty,
            ThreadTs = string.Empty, ConversationLabel = string.Empty, PluginState = "state",
        });
        await context.SaveChangesAsync();
    }
}
