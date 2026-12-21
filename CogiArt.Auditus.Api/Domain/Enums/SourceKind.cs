// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Enums;

/// <summary>
/// What kind of source an account reads. Stored as a number: append new values at the end, never renumber. WhatsApp and
/// Signal are read only in <see cref="SourceProcessingMode.NotifyOnly"/> (no AI); Telegram is notify-only until the owner switches the account to Distill mode (his own decision, per account; its reader then hands out the capped body and the context, see SourceProcessingRules); WhatsApp and Signal are linked devices whose
/// messages a helper process delivers (<see cref="SourceAuthKind.LinkedDevice"/>). Mastodon is a chat account whose notification
/// list holds the mentions, replies and direct messages addressed to the owner; it may use AI like Slack. Hacker News is a chat
/// account read without any credential through the public API: only direct replies of others to the owner's own items count.
/// Discourse is a chat account per forum (the host the owner typed), read with a read-only user API key: only mentions, replies,
/// quotes of the owner's posts and private messages count; it may use AI like Mastodon. Misskey is a chat account per server (the host
/// the owner typed), read with a read-only access token: only mentions, replies, quotes of the owner's notes, direct notes and 1:1
/// chat messages count; it may use AI like Mastodon. Plugin is a chat account read by an installed channel plugin (a script in the
/// sandbox, the plugin id is data on the account): only what the plugin reports as addressed to the owner counts; it may use AI, but a
/// new account is stored NotifyOnly like Telegram, so foreign code plus AI is the owner's own choice per account.
/// </summary>
public enum SourceKind
{
    Imap = 0,
    Slack = 1,
    Telegram = 2,
    WhatsApp = 3,
    Signal = 4,
    Mastodon = 5,
    Misskey = 6,
    HackerNews = 7,
    Discourse = 8,
    Plugin = 9,
}
