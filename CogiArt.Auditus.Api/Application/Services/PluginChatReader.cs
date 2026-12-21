// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;
using Microsoft.Extensions.Logging;

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>
/// Reads a channel plugin account through its installed plugin (design section 3). The plugin is loaded by the account's plugin id; a
/// missing or switched-off plugin writes <see cref="SourceAccountErrors.PluginMissing"/> and nothing runs. The plugin keeps its own
/// state in the account's <see cref="ChatCursorKind.PluginState"/> cursor, which is handed back as the next pass's cursor set and so
/// stored only after the messages; a null state keeps the old cursor. The window starts at the backlog boundary, or at its window
/// start while backlog budget remains, never before the retention floor. Messages whose external id (<see cref="PluginMessage.Key"/>)
/// is already known are dropped (a plugin may deliver one twice); of the rest, the live ones and then the backlog ones up to the
/// budget are taken (<see cref="NotificationFirstReadRule"/>), at most <see cref="SlackDefaults.MaxNewMessagesPerPass"/>.
/// <see cref="PluginReadResult.Complete"/> closes the backlog walk. Mode, preview and backlog flag follow
/// <see cref="NotificationReadModeRule"/> and <see cref="NotificationMessageMapper"/>; the bot switch acts in the message processor.
/// A run that did not end Ok stores no message and keeps the old cursor: sign-in required asks for a new sign-in, everything else
/// writes its fixed account error. A stored message is read again through the plugin's <c>readOne</c>; only an Ok answer without a
/// message is <see cref="ChatStoredStatus.Gone"/>. Log lines carry the account id and counts only.
/// </summary>
/// <param name="runtime">Loads the installed package and builds the run input</param>
/// <param name="runner">Runs the plugin in its sandbox</param>
/// <param name="clock">UTC now</param>
/// <param name="logger">Logs counts without content</param>
public sealed class PluginChatReader(
    PluginAccountRuntime runtime, IChannelPluginRunner runner, IAuditusClock clock, ILogger<PluginChatReader> logger) : IChatSourceKindReader
{
    public SourceKind Kind => SourceKind.Plugin;

    public async Task<ChatFetchResult> FetchNewAsync(
        SourceAccount account, MailboxCredential credential, SourceProcessingMode mode, IReadOnlyList<ChatCursor> cursors,
        IReadOnlySet<string> knownExternalIds, IReadOnlySet<string> aiExcludedExternalIds, CancellationToken cancellationToken,
        IReadOnlyList<ChatReadStateCandidate>? readState = null)
    {
        var load = await runtime.LoadAsync(account.PluginId, cancellationToken);
        if (load.Package is not { } package)
        {
            return Unchanged(cursors, load.Error);
        }

        if (PluginAccountRuntime.InputFor(package, account, credential.Secret) is not { } input)
        {
            return Unchanged(cursors, SourceAccountErrors.PluginFailed);
        }

        var now = clock.UtcNow;
        var stored = cursors.FirstOrDefault(cursor => cursor.CursorKind == ChatCursorKind.PluginState && cursor.ConversationId.Length == 0);
        var boundary = ChatBacklog.BoundaryOf(account, now);
        var budget = ChatBacklog.Remaining(account, now);
        var since = RetentionFloor.NoEarlierThan(
            budget > 0 ? ChatBacklog.WindowStart(boundary) : boundary, RetentionFloor.Of(now, PipelineDefaults.NoteRetentionDays));
        PluginReadResult result;
        try
        {
            result = await runner.ReadAsync(input, stored?.PluginState, since, SlackDefaults.MaxNewMessagesPerPass, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Reading plugin source account {AccountId} reached its time limit", account.Id);
            return Unchanged(cursors, SourceAccountErrors.PluginTimeLimit);
        }

        if (result.Outcome == PluginRunOutcome.SignInRequired)
        {
            return new ChatFetchResult([], cursors, SourceAccountErrors.SignInRequired, true, 0);
        }

        if (result.Outcome != PluginRunOutcome.Ok)
        {
            logger.LogWarning("Reading plugin source account {AccountId} ended with {Outcome}", account.Id, result.Outcome);
            return Unchanged(cursors, ErrorOf(result.Outcome));
        }

        var fresh = result.Messages
            .Where(message => !knownExternalIds.Contains(message.Key))
            .DistinctBy(message => message.Key, StringComparer.Ordinal)
            .OrderBy(message => message.Notification.CreatedUtc)
            .Select(message => message.Notification with { Id = message.Key })
            .ToList();
        var order = fresh.Select((notification, index) => (notification.Id, index))
            .ToDictionary(entry => entry.Id, entry => entry.index, StringComparer.Ordinal);
        var (taken, skipped) = NotificationFirstReadRule.Select(
            fresh, since, boundary, budget, SlackDefaults.MaxNewMessagesPerPass,
            Comparer<string>.Create((left, right) => order[left].CompareTo(order[right])));
        var readMode = NotificationReadModeRule.ReadModeOf(NotificationReadModeRule.StricterMode(mode, account), account);
        var messages = taken
            .Select(notification => NotificationMessageMapper.ToMessage(
                notification, MessagePlatform.Plugin, notification.Id, package.Manifest.Name, readMode, boundary))
            .ToList();
        if (skipped + result.Dropped > 0)
        {
            logger.LogInformation(
                "The plugin pass of source account {AccountId} skipped {Skipped} and the plugin dropped {Dropped} messages",
                account.Id, skipped, result.Dropped);
        }

        var next = result.State is null ? cursors : WithState(cursors, stored, account.Id, result.State, taken, now);
        return new ChatFetchResult(messages, next, null, false, skipped, result.Complete);
    }

    public async Task<ChatStoredFetch> FetchStoredAsync(
        SourceAccount account, MailboxCredential credential, MessageRef messageRef, IReadOnlySet<string> aiExcludedExternalIds,
        CancellationToken cancellationToken)
    {
        var load = await runtime.LoadAsync(account.PluginId, cancellationToken);
        if (load.Package is not { } package)
        {
            return new ChatStoredFetch(ChatStoredStatus.Unavailable);
        }

        if (PluginAccountRuntime.InputFor(package, account, credential.Secret) is not { } input)
        {
            return new ChatStoredFetch(ChatStoredStatus.Failed);
        }

        var (id, conversation) = PluginExternalId.Split(messageRef.ExternalId);
        PluginReadOneResult result;
        try
        {
            result = await runner.ReadOneAsync(input, id, conversation, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new ChatStoredFetch(ChatStoredStatus.Unavailable);
        }

        return result.Outcome switch
        {
            PluginRunOutcome.Ok when result.Message is null => new ChatStoredFetch(ChatStoredStatus.Gone),
            PluginRunOutcome.Ok => new ChatStoredFetch(
                ChatStoredStatus.Found,
                NotificationMessageMapper.ToMessage(
                    result.Message.Notification, MessagePlatform.Plugin, messageRef.ExternalId, messageRef.Subject,
                    NotificationReadModeRule.StoredModeOf(account, messageRef.ExcludedFromAi), ChatBacklog.BoundaryOf(account, clock.UtcNow))),
            PluginRunOutcome.SignInRequired => new ChatStoredFetch(ChatStoredStatus.SignInRequired),
            PluginRunOutcome.Failed => new ChatStoredFetch(ChatStoredStatus.Failed),
            _ => new ChatStoredFetch(ChatStoredStatus.Unavailable),
        };
    }

    /// <summary>
    /// The fixed account error of a run that did not end Ok (sign-in required is handled before).
    /// </summary>
    /// <param name="outcome">How the run ended</param>
    public static string ErrorOf(PluginRunOutcome outcome) => outcome switch
    {
        PluginRunOutcome.RateLimited => SourceAccountErrors.PluginRateLimited,
        PluginRunOutcome.Unavailable => SourceAccountErrors.PluginUnavailable,
        PluginRunOutcome.TimeLimit => SourceAccountErrors.PluginTimeLimit,
        PluginRunOutcome.SignInRequired => SourceAccountErrors.SignInRequired,
        _ => SourceAccountErrors.PluginFailed,
    };

    private static ChatFetchResult Unchanged(IReadOnlyList<ChatCursor> cursors, string? error) => new([], cursors, error, false, 0);

    private static List<ChatCursor> WithState(
        IReadOnlyList<ChatCursor> cursors, ChatCursor? stored, Guid accountId, string state, IReadOnlyList<AddressedNotification> taken,
        DateTime now) =>
        cursors
            .Where(cursor => cursor.CursorKind != ChatCursorKind.PluginState)
            .Append(new ChatCursor
            {
                Id = stored?.Id ?? Guid.NewGuid(),
                SourceAccountId = accountId,
                CursorKind = ChatCursorKind.PluginState,
                ConversationId = string.Empty,
                PluginState = state,
                LastActivityUtc = taken.Count == 0 ? stored?.LastActivityUtc : taken.Max(notification => notification.CreatedUtc),
                LastPolledUtc = now,
            })
            .ToList();
}
