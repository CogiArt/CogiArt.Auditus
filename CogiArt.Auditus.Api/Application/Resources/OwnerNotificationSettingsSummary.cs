// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// The notification settings as the web UI sees them. Never the bot token and never the whole chat number: whether a token is
/// stored, the bot's public name, whether a chat is paired and its last digits only.
/// </summary>
/// <param name="TelegramEnabled">Whether messages go out over Telegram</param>
/// <param name="HasBotToken">Whether a bot token is stored</param>
/// <param name="BotUserName">The bot's public name, or null</param>
/// <param name="Paired">Whether a chat is paired</param>
/// <param name="PairedUtc">When the chat was paired, or null</param>
/// <param name="ChatIdEnding">The last digits of the paired chat, or null</param>
/// <param name="Language">The message language</param>
/// <param name="ChannelState">What the last delivery found out about the channel</param>
/// <param name="LastSentUtc">When the last message was reserved, or null</param>
/// <param name="QuietHours">The quiet hours as text, read-only</param>
/// <param name="TimeZoneId">The installation's time zone the quiet hours follow</param>
/// <param name="SecurityAlertsReach">Whether a security alert reaches the owner as the settings stand</param>
public sealed record OwnerNotificationSettingsSummary(
    bool TelegramEnabled,
    bool HasBotToken,
    string? BotUserName,
    bool Paired,
    DateTime? PairedUtc,
    string? ChatIdEnding,
    string Language,
    OwnerNotificationChannelState ChannelState,
    DateTime? LastSentUtc,
    string QuietHours,
    string TimeZoneId,
    bool SecurityAlertsReach)
{
    public override string ToString() => nameof(OwnerNotificationSettingsSummary);
}
