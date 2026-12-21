// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Handlers;
using CogiArt.Auditus.Api.Application.Queries;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// The stores of channel plugins and plugin accounts: install, conditional update, enable, removal only without accounts, plugin
/// accounts always NotifyOnly with a duplicate check and a plugin check, the conditional secret replacement, the settings of a plugin's
/// accounts, and the plugin name and open-link host on account and note summaries.
/// </summary>
[TestFixture]
public class ChannelPluginRepositoryTests
{
    private const string PluginId = "hacker-news";
    private const string OtherPluginId = "github";
    private const string KeyedId = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
    private const string OtherKeyedId = "ABCDEFGHIJKLMNOPQRSTUVWXY2";
    private const string Sha = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
    private const string NewSha = "fedcba9876543210fedcba9876543210fedcba9876543210fedcba9876543210";
    private const string OpenHost = "news.ycombinator.com";
    private const string StoredSecret = "protected-json";
    private const string NewSecret = "protected-json-renewed";
    private const string Settings = "{\"user\":\"anna\"}";

    private static readonly DateTime Now = new(2026, 12, 15, 8, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan LockWait = TimeSpan.FromMilliseconds(700);
    private static readonly TimeSpan LockRelease = TimeSpan.FromSeconds(10);

    [SetUp]
    public async Task SetUp() => await TestDatabase.ResetAsync();

    [Test]
    public async Task Install_stores_an_enabled_plugin_and_a_second_install_conflicts()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new ChannelPluginRepository(context);

        (await repository.SaveAsync(Plugin(PluginId), null, CancellationToken.None)).ShouldBe(ChannelPluginSaveResult.Installed);
        (await repository.SaveAsync(Plugin(PluginId), null, CancellationToken.None)).ShouldBe(ChannelPluginSaveResult.Conflict);

        var stored = await repository.FindAsync(PluginId, CancellationToken.None);
        stored.ShouldNotBeNull();
        stored.IsEnabled.ShouldBeTrue();
        stored.OpenLinkHost.ShouldBe(OpenHost);
        stored.Package.ShouldBe(new byte[] { 1, 2, 3 });
    }

    [Test]
    public async Task Update_writes_only_while_the_stored_hash_is_the_expected_one_and_keeps_the_switch()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new ChannelPluginRepository(context);
        await repository.SaveAsync(Plugin(PluginId), null, CancellationToken.None);
        await repository.SetEnabledAsync(PluginId, false, Now, CancellationToken.None);
        var update = Plugin(PluginId);
        update.Version = "1.1.0";
        update.Sha256 = NewSha;
        update.OpenLinkHost = null;

        (await repository.SaveAsync(update, NewSha, CancellationToken.None)).ShouldBe(ChannelPluginSaveResult.Conflict);
        (await repository.SaveAsync(update, Sha, CancellationToken.None)).ShouldBe(ChannelPluginSaveResult.Updated);
        (await repository.SaveAsync(update, Sha, CancellationToken.None)).ShouldBe(ChannelPluginSaveResult.Conflict);
        (await repository.SaveAsync(Plugin("not-installed"), Sha, CancellationToken.None)).ShouldBe(ChannelPluginSaveResult.Conflict);

        var stored = await repository.FindAsync(PluginId, CancellationToken.None);
        stored!.Version.ShouldBe("1.1.0");
        stored.Sha256.ShouldBe(NewSha);
        stored.OpenLinkHost.ShouldBeNull();
        stored.IsEnabled.ShouldBeFalse();
    }

    [Test]
    public async Task List_counts_the_accounts_and_remove_refuses_a_plugin_in_use()
    {
        await using var context = TestDatabase.CreateContext();
        var plugins = new ChannelPluginRepository(context);
        await plugins.SaveAsync(Plugin(PluginId), null, CancellationToken.None);
        await plugins.SaveAsync(Plugin(OtherPluginId), null, CancellationToken.None);
        (await new SourceAccountRepository(context).AddPluginAsync(Account(), null, CancellationToken.None)).ShouldBe(PluginAccountAddResult.Added);

        var listed = await plugins.ListAsync(CancellationToken.None);
        listed.Select(entry => (entry.Plugin.Id, entry.Accounts)).ShouldBe([(OtherPluginId, 0), (PluginId, 1)], ignoreOrder: true);

        var refused = await plugins.RemoveAsync(PluginId, CancellationToken.None);
        refused.Result.ShouldBe(ChannelPluginRemoveResult.InUse);
        refused.Accounts.ShouldBe(1);
        (await plugins.RemoveAsync(OtherPluginId, CancellationToken.None)).Result.ShouldBe(ChannelPluginRemoveResult.Removed);
        (await plugins.RemoveAsync(OtherPluginId, CancellationToken.None)).Result.ShouldBe(ChannelPluginRemoveResult.NotFound);
        (await plugins.FindAsync(PluginId, CancellationToken.None)).ShouldNotBeNull();
    }

    [Test]
    public async Task Set_enabled_answers_false_for_a_plugin_that_is_not_installed()
    {
        await using var context = TestDatabase.CreateContext();

        (await new ChannelPluginRepository(context).SetEnabledAsync(PluginId, true, Now, CancellationToken.None)).ShouldBeFalse();
    }

    [Test]
    public async Task A_plugin_account_is_stored_notify_only_once_per_plugin_and_user()
    {
        await InstallAsync(PluginId, OtherPluginId);
        await using var context = TestDatabase.CreateContext();
        var repository = new SourceAccountRepository(context);
        var account = Account();
        account.ProcessingMode = SourceProcessingMode.Distill;

        (await repository.AddPluginAsync(account, null, CancellationToken.None)).ShouldBe(PluginAccountAddResult.Added);
        (await repository.AddPluginAsync(Account(), null, CancellationToken.None)).ShouldBe(PluginAccountAddResult.Exists);
        (await repository.AddPluginAsync(Account(OtherPluginId), null, CancellationToken.None)).ShouldBe(PluginAccountAddResult.Added);
        (await repository.AddPluginAsync(Account(externalUserId: OtherKeyedId), null, CancellationToken.None)).ShouldBe(PluginAccountAddResult.Added);

        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.CountAsync()).ShouldBe(3);
        (await check.SourceAccounts.SingleAsync(stored => stored.Id == account.Id)).ProcessingMode.ShouldBe(SourceProcessingMode.NotifyOnly);
    }

    [Test]
    public async Task A_plugin_account_of_a_missing_or_disabled_plugin_is_refused()
    {
        await InstallAsync(PluginId);
        await using var context = TestDatabase.CreateContext();
        var repository = new SourceAccountRepository(context);

        (await repository.AddPluginAsync(Account(OtherPluginId), null, CancellationToken.None)).ShouldBe(PluginAccountAddResult.PluginMissing);
        await new ChannelPluginRepository(context).SetEnabledAsync(PluginId, false, Now, CancellationToken.None);
        (await repository.AddPluginAsync(Account(), null, CancellationToken.None)).ShouldBe(PluginAccountAddResult.PluginMissing);

        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.CountAsync()).ShouldBe(0);
    }

    [TestCase("pair")]
    [TestCase("empty-secret")]
    [TestCase("no-plugin")]
    [TestCase("no-settings")]
    [TestCase("long-settings")]
    [TestCase("no-user-id")]
    [TestCase("raw-user-id")]
    [TestCase("host-case")]
    public async Task An_invalid_plugin_account_is_refused_before_the_database(string defect)
    {
        var account = Account();
        switch (defect)
        {
            case "pair": account.AuthKind = SourceAuthKind.MisskeyToken; break;
            case "empty-secret": account.ProtectedSecret = string.Empty; break;
            case "no-plugin": account.PluginId = null; break;
            case "no-settings": account.PluginSettings = null; break;
            case "long-settings": account.PluginSettings = new string('x', 2001); break;
            case "no-user-id": account.PluginUserId = null; break;
            case "raw-user-id": account.ExternalUserId = "anna"; break;
            case "host-case": account.Host = "Forum.Example"; break;
        }

        await using var context = TestDatabase.CreateContext();

        await Should.ThrowAsync<ArgumentException>(() => new SourceAccountRepository(context).AddPluginAsync(account, null, CancellationToken.None));
    }

    [Test]
    public async Task The_secret_is_replaced_only_while_it_is_the_used_one_and_clears_the_sign_in_flag()
    {
        await InstallAsync(PluginId);
        await using var context = TestDatabase.CreateContext();
        var repository = new SourceAccountRepository(context);
        var account = Account();
        await repository.AddPluginAsync(account, null, CancellationToken.None);
        await repository.MarkNeedsSignInAsync(account.Id, StoredSecret, CancellationToken.None);

        (await repository.SaveRenewedPluginSecretAsync(account.Id, "other", NewSecret, CancellationToken.None)).ShouldBeFalse();
        (await repository.SaveRenewedPluginSecretAsync(account.Id, StoredSecret, NewSecret, CancellationToken.None)).ShouldBeTrue();
        await Should.ThrowAsync<ArgumentException>(
            () => repository.SaveRenewedPluginSecretAsync(account.Id, NewSecret, string.Empty, CancellationToken.None));

        var stored = await repository.FindAsync(account.Id, CancellationToken.None);
        stored!.ProtectedSecret.ShouldBe(NewSecret);
        stored.NeedsSignIn.ShouldBeFalse();
    }

    [Test]
    public async Task The_settings_of_a_plugins_accounts_are_listed_by_plugin()
    {
        await InstallAsync(PluginId, OtherPluginId);
        await using var context = TestDatabase.CreateContext();
        var repository = new SourceAccountRepository(context);
        await repository.AddPluginAsync(Account(), null, CancellationToken.None);
        await repository.AddPluginAsync(Account(OtherPluginId), null, CancellationToken.None);

        (await repository.ListPluginSettingsAsync(PluginId, CancellationToken.None)).ShouldBe([Settings]);
        (await repository.ListPluginSettingsAsync("not-installed", CancellationToken.None)).ShouldBeEmpty();
    }

    [Test]
    public async Task The_account_summary_carries_the_plugin_id_and_name()
    {
        await InstallAsync(PluginId);
        await using var context = TestDatabase.CreateContext();
        var repository = new SourceAccountRepository(context);
        await repository.AddPluginAsync(Account(), null, CancellationToken.None);

        var summary = (await new ListSourceAccountsQueryHandler(repository, new ChannelPluginRepository(context)).Handle(new ListSourceAccountsQuery(), CancellationToken.None)).Single();

        summary.Kind.ShouldBe(SourceKind.Plugin);
        summary.PluginId.ShouldBe(PluginId);
        summary.PluginName.ShouldBe("Hacker News plugin");
        summary.ProcessingMode.ShouldBe(SourceProcessingMode.NotifyOnly);
        summary.AiAllowed.ShouldBeTrue();
    }

    [Test]
    public async Task The_note_summary_carries_the_plugin_id_name_and_open_link_host()
    {
        await InstallAsync(PluginId);
        await using var context = TestDatabase.CreateContext();
        var account = Account();
        await new SourceAccountRepository(context).AddPluginAsync(account, null, CancellationToken.None);
        var messageId = await AddNoteAsync(account.Id);

        var note = await new MessageRepository(context).FindNoteAsync(messageId, CancellationToken.None);

        note.ShouldNotBeNull();
        note.PluginId.ShouldBe(PluginId);
        note.PluginName.ShouldBe("Hacker News plugin");
        note.PluginOpenLinkHost.ShouldBe(OpenHost);
        note.FromMailbox.ShouldBeFalse();
    }

    [Test]
    public async Task The_plugin_state_is_written_and_replaced_by_the_normal_cursor_write()
    {
        await InstallAsync(PluginId);
        var account = Account();
        await using (var context = TestDatabase.CreateContext())
        {
            await new SourceAccountRepository(context).AddPluginAsync(account, null, CancellationToken.None);
        }

        var cursor = new ChatCursor
        {
            Id = Guid.NewGuid(), SourceAccountId = account.Id, CursorKind = ChatCursorKind.PluginState, PluginState = "first",
        };
        await using (var context = TestDatabase.CreateContext())
        {
            await new ChatCursorRepository(context).ReplaceAsync(account.Id, [cursor], CancellationToken.None);
        }

        await using (var context = TestDatabase.CreateContext())
        {
            var repository = new ChatCursorRepository(context);
            (await repository.ListAsync(account.Id, CancellationToken.None)).ShouldHaveSingleItem().PluginState.ShouldBe("first");
            cursor.PluginState = "second";
            await repository.ReplaceAsync(account.Id, [cursor], CancellationToken.None);
        }

        await using (var context = TestDatabase.CreateContext())
        {
            (await new ChatCursorRepository(context).ListAsync(account.Id, CancellationToken.None))
                .ShouldHaveSingleItem().PluginState.ShouldBe("second");
        }
    }

    [Test]
    public async Task The_link_source_of_a_plugin_note_carries_the_open_link_template_and_the_host_field()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            var plugin = Plugin(PluginId);
            plugin.OpenLink = "https://{server}/item/{id}";
            plugin.HostFieldKey = "server";
            await new ChannelPluginRepository(context).SaveAsync(plugin, null, CancellationToken.None);
        }

        var account = Account();
        await using (var context = TestDatabase.CreateContext())
        {
            await new SourceAccountRepository(context).AddPluginAsync(account, null, CancellationToken.None);
        }

        var messageId = await AddNoteAsync(account.Id);
        await using var reading = TestDatabase.CreateContext();
        var source = (await new MessageRepository(reading).ListLinkSourcesAsync([messageId], CancellationToken.None))[messageId];

        source.PluginOpenLink.ShouldBe("https://{server}/item/{id}");
        source.PluginHostFieldKey.ShouldBe("server");
    }

    [Test]
    public async Task A_locked_update_hands_the_account_settings_to_the_check_and_a_refusal_writes_nothing()
    {
        await InstallAsync(PluginId);
        await using (var context = TestDatabase.CreateContext())
        {
            await new SourceAccountRepository(context).AddPluginAsync(Account(), Sha, CancellationToken.None);
        }

        var update = Plugin(PluginId);
        update.Sha256 = NewSha;
        update.Version = "2.0.0";
        IReadOnlyList<string>? seen = null;
        await using (var context = TestDatabase.CreateContext())
        {
            (await new ChannelPluginRepository(context).UpdateAsync(update, Sha, settings => { seen = settings; return true; }, CancellationToken.None))
                .ShouldBe(ChannelPluginSaveResult.FieldInUse);
        }

        seen.ShouldBe([Settings]);
        await using (var context = TestDatabase.CreateContext())
        {
            var repository = new ChannelPluginRepository(context);
            (await repository.FindAsync(PluginId, CancellationToken.None))!.Sha256.ShouldBe(Sha);
            (await repository.UpdateAsync(update, NewSha, _ => false, CancellationToken.None)).ShouldBe(ChannelPluginSaveResult.Conflict);
            (await repository.UpdateAsync(update, Sha, _ => false, CancellationToken.None)).ShouldBe(ChannelPluginSaveResult.Updated);
        }
    }

    [Test]
    public async Task An_account_checked_against_an_older_package_is_refused()
    {
        await InstallAsync(PluginId);
        await using var context = TestDatabase.CreateContext();
        var repository = new SourceAccountRepository(context);

        (await repository.AddPluginAsync(Account(), NewSha, CancellationToken.None)).ShouldBe(PluginAccountAddResult.PluginMissing);
        (await repository.AddPluginAsync(Account(), Sha, CancellationToken.None)).ShouldBe(PluginAccountAddResult.Added);
        (await repository.AddPluginAsync(Account(), Sha, CancellationToken.None)).ShouldBe(PluginAccountAddResult.Exists);
    }

    [Test]
    public async Task Switching_a_plugin_on_clears_plugin_missing_and_no_other_error()
    {
        await InstallAsync(PluginId);
        var missing = Account();
        var failed = Account(externalUserId: OtherKeyedId);
        await using (var context = TestDatabase.CreateContext())
        {
            var accounts = new SourceAccountRepository(context);
            await accounts.AddPluginAsync(missing, null, CancellationToken.None);
            await accounts.AddPluginAsync(failed, null, CancellationToken.None);
            await context.SourceAccounts.Where(account => account.Id == missing.Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(account => account.LastError, SourceAccountErrors.PluginMissing));
            await context.SourceAccounts.Where(account => account.Id == failed.Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(account => account.LastError, SourceAccountErrors.PluginFailed));
        }

        await using (var context = TestDatabase.CreateContext())
        {
            var repository = new ChannelPluginRepository(context);
            await repository.SetEnabledAsync(PluginId, false, Now, CancellationToken.None);
            (await context.SourceAccounts.AsNoTracking().SingleAsync(account => account.Id == missing.Id)).LastError
                .ShouldBe(SourceAccountErrors.PluginMissing);
            await repository.SetEnabledAsync(PluginId, true, Now, CancellationToken.None);
        }

        await using var reading = TestDatabase.CreateContext();
        (await reading.SourceAccounts.SingleAsync(account => account.Id == missing.Id)).LastError.ShouldBeNull();
        (await reading.SourceAccounts.SingleAsync(account => account.Id == failed.Id)).LastError.ShouldBe(SourceAccountErrors.PluginFailed);
    }

    [Test]
    public async Task An_update_waits_for_an_account_insert_that_holds_the_plugin_row_and_then_sees_its_settings()
    {
        await InstallAsync(PluginId);
        await using var inserting = TestDatabase.CreateContext();
        await using var insert = await inserting.Database.BeginTransactionAsync();
        await inserting.Database.ExecuteSqlAsync($"SELECT 1 FROM channel_plugin WHERE id = {PluginId} FOR SHARE");
        inserting.SourceAccounts.Add(Account());
        await inserting.SaveChangesAsync();

        var checkCalled = new TaskCompletionSource<IReadOnlyList<string>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var update = Plugin(PluginId);
        update.Sha256 = NewSha;
        await using var updating = TestDatabase.CreateContext();
        var updated = new ChannelPluginRepository(updating).UpdateAsync(
            update, Sha, settings => { checkCalled.TrySetResult(settings); return false; }, CancellationToken.None);

        (await Task.WhenAny(checkCalled.Task, Task.Delay(LockWait))).ShouldNotBe(checkCalled.Task);
        await insert.CommitAsync();

        (await checkCalled.Task.WaitAsync(LockRelease)).ShouldBe([Settings]);
        (await updated.WaitAsync(LockRelease)).ShouldBe(ChannelPluginSaveResult.Updated);
    }

    [Test]
    public async Task An_account_insert_waits_for_an_update_that_holds_the_plugin_row_and_then_sees_the_new_hash()
    {
        await InstallAsync(PluginId);
        await using var updating = TestDatabase.CreateContext();
        await using var update = await updating.Database.BeginTransactionAsync();
        await updating.Database.ExecuteSqlAsync($"UPDATE channel_plugin SET sha256 = {NewSha} WHERE id = {PluginId}");

        await using var inserting = TestDatabase.CreateContext();
        var added = new SourceAccountRepository(inserting).AddPluginAsync(Account(), Sha, CancellationToken.None);

        (await Task.WhenAny(added, Task.Delay(LockWait))).ShouldNotBe(added);
        await update.CommitAsync();

        (await added.WaitAsync(LockRelease)).ShouldBe(PluginAccountAddResult.PluginMissing);
        await using var reading = TestDatabase.CreateContext();
        (await reading.SourceAccounts.CountAsync(account => account.PluginId == PluginId)).ShouldBe(0);
    }

    private static async Task<Guid> AddNoteAsync(Guid accountId)
    {
        var messageId = Guid.NewGuid();
        await using var context = TestDatabase.CreateContext();
        context.MessageRefs.Add(new MessageRef
        {
            Id = messageId, SourceAccountId = accountId, ExternalId = "item-1", Platform = MessagePlatform.Plugin, SenderName = "bob",
            SenderAddress = "bob", Subject = "Reply", ReceivedUtc = Now, State = ProcessingState.Distilled, CreatedUtc = Now,
            ChatContext = ChatContext.Reply, ExcludedFromAi = true,
        });
        context.MessageNotes.Add(new MessageNote
        {
            Id = Guid.NewGuid(), MessageRefId = messageId, Topic = "Reply", Gist = "A reply", Importance = 2, Kind = NoteKind.Notification,
            Reason = "r", GistKind = NoteGistKind.Preview, WithoutAi = true, CreatedUtc = Now, ExpiresUtc = Now.AddDays(30), Language = "en",
        });
        await context.SaveChangesAsync();
        return messageId;
    }

    private static async Task InstallAsync(params string[] pluginIds)
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new ChannelPluginRepository(context);
        foreach (var pluginId in pluginIds)
        {
            (await repository.SaveAsync(Plugin(pluginId), null, CancellationToken.None)).ShouldBe(ChannelPluginSaveResult.Installed);
        }
    }

    private static ChannelPlugin Plugin(string id) => new()
    {
        Id = id, Version = "1.0.0", Name = id == PluginId ? "Hacker News plugin" : "GitHub plugin", Package = [1, 2, 3], Sha256 = Sha,
        IsSigned = false, OpenLinkHost = OpenHost, InstalledUtc = Now, UpdatedUtc = Now,
    };

    private static SourceAccount Account(string pluginId = PluginId, string externalUserId = KeyedId) => new()
    {
        Id = Guid.NewGuid(), Kind = SourceKind.Plugin, AuthKind = SourceAuthKind.PluginCredential, DisplayName = "Anna",
        Host = string.Empty, UserName = "anna", ProtectedSecret = StoredSecret, IsEnabled = true, CreatedUtc = Now,
        ExternalUserId = externalUserId, PluginId = pluginId, PluginSettings = Settings, PluginUserId = "u1",
    };
}
