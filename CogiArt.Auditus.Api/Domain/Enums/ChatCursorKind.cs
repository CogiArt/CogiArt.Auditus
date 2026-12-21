// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Enums;

/// <summary>
/// What a chat cursor tracks. <see cref="DialogList"/> is the one row per Telegram account whose last activity time is the watermark of
/// the dialog-list scan. <see cref="NotificationList"/> is a row of an account whose provider keeps a paged list of notifications
/// (Mastodon: one row with an empty conversation id; Misskey: two rows, the notification row with an empty conversation id and the
/// chat row with the conversation id "chat"): its last timestamp is the newest id handled and its last activity time is that item's
/// creation time. <see cref="PluginState"/> is the one row per channel plugin account whose plugin state (the opaque string the script
/// returned, at most 2,000 characters) is stored after the messages of the run were stored. Stored as a number: append new values at the end, never renumber.
/// </summary>
public enum ChatCursorKind
{
    Conversation = 0,
    Thread = 1,
    MentionSearch = 2,
    OwnMessageSearch = 3,
    DialogList = 4,
    NotificationList = 5,
    PluginState = 6,
}
