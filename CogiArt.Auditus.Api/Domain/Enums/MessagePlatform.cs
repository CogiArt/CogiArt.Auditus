// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Enums;

/// <summary>
/// The platform a message came from. A mail account may carry Mail and the platforms recognised from a mail's sender; every chat
/// account carries exactly its own platform. <see cref="Plugin"/> is every message read by a channel plugin; which plugin is data on
/// the account. Stored as a number: append new values at the end, never renumber.
/// </summary>
public enum MessagePlatform
{
    Mail = 0,
    LinkedIn = 1,
    Reddit = 2,
    Slack = 3,
    Telegram = 4,
    WhatsApp = 5,
    Signal = 6,
    Mastodon = 7,
    Misskey = 8,
    HackerNews = 9,
    Discourse = 10,
    Discord = 11,
    TikTok = 12,
    Snapchat = 13,
    Quora = 14,
    Pinterest = 15,
    Tumblr = 16,
    Teams = 17,
    Facebook = 18,
    Instagram = 19,
    Plugin = 20,
}
