// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.ChannelPlugins;
using CogiArt.Auditus.Tests.ChannelPlugins;
using CogiArt.Auditus.Tests.Integration;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// The chat reader of channel plugin accounts with a fake runner: a missing or switched-off plugin writes PluginMissing without a
/// run; the window and the stored state reach the plugin; known ids are dropped; the new state goes into the PluginState cursor
/// (a null state keeps the old cursor); a run that did not end Ok keeps the cursors and hands out nothing; a stored message is read
/// again by id and conversation, and only an Ok answer without a message is gone.
/// </summary>
[TestFixture]
public sealed class PluginChatReaderTests
{
    private const string PluginId = "hacker-news";
    private static readonly DateTime Now = new(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);

    private InMemoryChannelPluginRepository _plugins = null!;
    private FakeChannelPluginRunner _runner = null!;
    private PluginChatReader _reader = null!;

    [SetUp]
    public void SetUp()
    {
        _plugins = new InMemoryChannelPluginRepository();
        var package = PluginZip.Valid();
        _plugins.Plugins[PluginId] = new ChannelPlugin
        {
            Id = PluginId, Version = "1.0.0", Name = "Hacker News", Package = package, Sha256 = PluginPackageReader.HashOf(package),
            IsEnabled = true,
        };
        _runner = new FakeChannelPluginRunner();
        _reader = new PluginChatReader(
            new PluginAccountRuntime(_plugins, new PluginPackageReader(null, new PluginScriptShape())), _runner, new FixedClock(Now),
            NullLogger<PluginChatReader>.Instance);
    }

    [Test]
    public async Task A_missing_or_switched_off_plugin_writes_plugin_missing_without_a_run()
    {
        _plugins.Plugins[PluginId].IsEnabled = false;
        var result = await FetchAsync(Account(), []);
        result.LastError.ShouldBe(SourceAccountErrors.PluginMissing);
        _runner.Reads.ShouldBeEmpty();

        _plugins.Plugins.Clear();
        (await FetchAsync(Account(), [])).LastError.ShouldBe(SourceAccountErrors.PluginMissing);
        _runner.Reads.ShouldBeEmpty();
    }

    [Test]
    public async Task The_plugin_gets_settings_secrets_identity_state_and_the_backlog_window()
    {
        var cursor = StateCursor("old");
        _runner.Read = new PluginReadResult(PluginRunOutcome.Ok, [], null, true, 0);
        await FetchAsync(Account(), [cursor]);

        var read = _runner.Reads.ShouldHaveSingleItem();
        read.State.ShouldBe("old");
        read.Input.Settings["server"].ShouldBe("example.org");
        read.Input.Account.ShouldBe(new PluginAccountIdentity("u1", "Owner"));
        read.SinceUtc.ShouldBe(Boundary.AddDays(-SlackDefaults.InitialBackfillDays));
        read.MaxMessages.ShouldBe(SlackDefaults.MaxNewMessagesPerPass);
    }

    [Test]
    public async Task A_closed_backlog_starts_the_window_at_the_boundary()
    {
        var account = Account();
        account.ChatBacklogClosedUtc = Now.AddHours(-1);
        _runner.Read = new PluginReadResult(PluginRunOutcome.Ok, [], null, true, 0);
        await FetchAsync(account, []);
        _runner.Reads.ShouldHaveSingleItem().SinceUtc.ShouldBe(Boundary);
    }

    [Test]
    public async Task New_messages_are_handed_out_known_ones_dropped_and_the_state_is_kept_in_the_cursor()
    {
        _runner.Read = new PluginReadResult(
            PluginRunOutcome.Ok, [Message("1", "c"), Message("2", null), Message("3", null)], "next", true, 0);
        var result = await FetchAsync(Account(), [StateCursor("old")], known: ["2"]);

        result.LastError.ShouldBeNull();
        result.Messages.Select(message => message.ExternalId).ShouldBe(["c|1", "3"]);
        result.Messages.ShouldAllBe(message => message.Platform == MessagePlatform.Plugin && message.Subject == "Hacker News (example)");
        result.BacklogWalked.ShouldBeTrue();
        var state = result.Cursors.ShouldHaveSingleItem();
        state.CursorKind.ShouldBe(ChatCursorKind.PluginState);
        state.PluginState.ShouldBe("next");
    }

    [Test]
    public async Task A_null_state_keeps_the_old_cursor()
    {
        var cursor = StateCursor("old");
        _runner.Read = new PluginReadResult(PluginRunOutcome.Ok, [Message("1", null)], null, false, 0);
        var result = await FetchAsync(Account(), [cursor]);
        result.Cursors.ShouldHaveSingleItem().ShouldBeSameAs(cursor);
        result.BacklogWalked.ShouldBeFalse();
    }

    [TestCase(PluginRunOutcome.RateLimited, SourceAccountErrors.PluginRateLimited)]
    [TestCase(PluginRunOutcome.Unavailable, SourceAccountErrors.PluginUnavailable)]
    [TestCase(PluginRunOutcome.TimeLimit, SourceAccountErrors.PluginTimeLimit)]
    [TestCase(PluginRunOutcome.Failed, SourceAccountErrors.PluginFailed)]
    public async Task A_run_that_did_not_end_ok_keeps_the_cursor_and_hands_out_nothing(PluginRunOutcome outcome, string error)
    {
        var cursor = StateCursor("old");
        _runner.Read = PluginReadResult.Ended(outcome);
        var result = await FetchAsync(Account(), [cursor]);
        result.LastError.ShouldBe(error);
        result.SignInRequired.ShouldBeFalse();
        result.Messages.ShouldBeEmpty();
        result.Cursors.ShouldHaveSingleItem().ShouldBeSameAs(cursor);
    }

    [Test]
    public async Task A_refused_credential_asks_for_a_new_sign_in()
    {
        _runner.Read = PluginReadResult.Ended(PluginRunOutcome.SignInRequired);
        var result = await FetchAsync(Account(), []);
        result.SignInRequired.ShouldBeTrue();
        result.LastError.ShouldBe(SourceAccountErrors.SignInRequired);
    }

    [Test]
    public async Task A_stored_message_is_read_again_by_id_and_conversation()
    {
        var reference = new MessageRef { ExternalId = "c|1", Subject = "Hacker News" };
        _runner.ReadOne = new PluginReadOneResult(PluginRunOutcome.Ok, Message("1", "c"));
        var found = await _reader.FetchStoredAsync(Account(), Credential(), reference, new HashSet<string>(), CancellationToken.None);
        found.Status.ShouldBe(ChatStoredStatus.Found);
        found.Message!.ExternalId.ShouldBe("c|1");
        _runner.ReadOnes.ShouldHaveSingleItem().ShouldBe(("1", "c"));

        _runner.ReadOne = new PluginReadOneResult(PluginRunOutcome.Ok, null);
        (await _reader.FetchStoredAsync(Account(), Credential(), reference, new HashSet<string>(), CancellationToken.None))
            .Status.ShouldBe(ChatStoredStatus.Gone);

        _runner.ReadOne = new PluginReadOneResult(PluginRunOutcome.RateLimited, null);
        (await _reader.FetchStoredAsync(Account(), Credential(), reference, new HashSet<string>(), CancellationToken.None))
            .Status.ShouldBe(ChatStoredStatus.Unavailable);

        _plugins.Plugins.Clear();
        (await _reader.FetchStoredAsync(Account(), Credential(), reference, new HashSet<string>(), CancellationToken.None))
            .Status.ShouldBe(ChatStoredStatus.Unavailable);
    }

    [TestCase(PluginRunOutcome.Ok, ChatStoredStatus.Gone)]
    [TestCase(PluginRunOutcome.Failed, ChatStoredStatus.Failed)]
    [TestCase(PluginRunOutcome.Unavailable, ChatStoredStatus.Unavailable)]
    [TestCase(PluginRunOutcome.RateLimited, ChatStoredStatus.Unavailable)]
    [TestCase(PluginRunOutcome.TimeLimit, ChatStoredStatus.Unavailable)]
    [TestCase(PluginRunOutcome.SignInRequired, ChatStoredStatus.SignInRequired)]
    public async Task Every_read_one_outcome_without_a_message_has_its_stored_status(PluginRunOutcome outcome, ChatStoredStatus expected)
    {
        _runner.ReadOne = new PluginReadOneResult(outcome, null);

        (await FetchStoredAsync()).Status.ShouldBe(expected);
        _runner.ReadOnes.ShouldHaveSingleItem().ShouldBe(("1", "c"));
    }

    [Test]
    public async Task A_cancelled_read_one_is_unavailable()
    {
        _runner.Throws = new OperationCanceledException();
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        (await _reader.FetchStoredAsync(Account(), Credential(), StoredReference(), new HashSet<string>(), cancelled.Token))
            .Status.ShouldBe(ChatStoredStatus.Unavailable);
    }

    [Test]
    public async Task A_missing_or_switched_off_plugin_is_unavailable_without_a_run()
    {
        _plugins.Plugins[PluginId].IsEnabled = false;
        (await FetchStoredAsync()).Status.ShouldBe(ChatStoredStatus.Unavailable);

        _plugins.Plugins.Clear();
        (await FetchStoredAsync()).Status.ShouldBe(ChatStoredStatus.Unavailable);
        _runner.ReadOnes.ShouldBeEmpty();
    }

    [Test]
    public async Task An_unusable_secret_is_failed_without_a_run()
    {
        (await _reader.FetchStoredAsync(
                Account(), MailboxCredential.AccessToken("not json"), StoredReference(), new HashSet<string>(), CancellationToken.None))
            .Status.ShouldBe(ChatStoredStatus.Failed);
        _runner.ReadOnes.ShouldBeEmpty();
    }

    private Task<ChatStoredFetch> FetchStoredAsync() =>
        _reader.FetchStoredAsync(Account(), Credential(), StoredReference(), new HashSet<string>(), CancellationToken.None);

    private static MessageRef StoredReference() => new() { ExternalId = "c|1", Subject = "Hacker News" };

    private static DateTime Boundary => Now.AddDays(-1);

    private Task<ChatFetchResult> FetchAsync(SourceAccount account, IReadOnlyList<ChatCursor> cursors, string[]? known = null) =>
        _reader.FetchNewAsync(
            account, Credential(), SourceProcessingMode.NotifyOnly, cursors, new HashSet<string>(known ?? []), new HashSet<string>(),
            CancellationToken.None);

    private static MailboxCredential Credential() => MailboxCredential.AccessToken("{\"token\":\"secret\"}");

    private static SourceAccount Account() => new()
    {
        Id = Guid.NewGuid(),
        Kind = SourceKind.Plugin,
        AuthKind = SourceAuthKind.PluginCredential,
        DisplayName = "Plugin",
        Host = "example.org",
        UserName = "Owner",
        ProtectedSecret = "protected",
        PluginId = PluginId,
        PluginSettings = "{\"server\":\"example.org\",\"user\":\"me\"}",
        PluginUserId = "u1",
        ExternalUserId = "ABCDEFGHIJKLMNOPQRSTUVWXYZ",
        ProcessingMode = SourceProcessingMode.NotifyOnly,
        NotifyPreviewEnabled = true,
        CreatedUtc = Boundary,
        ChatBacklogBoundaryUtc = Boundary,
    };

    private static ChatCursor StateCursor(string state) => new()
    {
        Id = Guid.NewGuid(), CursorKind = ChatCursorKind.PluginState, PluginState = state, ConversationId = string.Empty,
    };

    private static PluginMessage Message(string id, string? conversation) => new(
        id, conversation,
        new AddressedNotification(id, id, NetworkNotificationKind.Reply, "Sender", "sender@example.org", "Hello", Now.AddMinutes(-5), false, null));
}
