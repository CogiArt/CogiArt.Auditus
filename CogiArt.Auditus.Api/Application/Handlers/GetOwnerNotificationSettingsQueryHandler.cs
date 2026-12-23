// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Services;
using System.Globalization;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Application.OwnerNotifications;
using CogiArt.Auditus.Api.Application.Queries;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Options;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Reads the notification settings for the web UI: whether a token is stored (never the token), the bot's public name, whether a chat
/// is paired and its last digits (never the whole number), the language, the channel state, the last send time,
/// the quiet hours as text and the time zone they follow.
/// </summary>
/// <param name="settings">Reads the single settings row</param>
/// <param name="options">Names the installation's time zone</param>
/// <param name="deployment">The run mode, which decides whether the switch can silence a security alert</param>
public sealed class GetOwnerNotificationSettingsQueryHandler(
    IOwnerNotificationSettingsRepository settings, IOptions<AuditusOptions> options,
    IOptions<DeploymentOptions> deployment)
    : IRequestHandler<GetOwnerNotificationSettingsQuery, OwnerNotificationSettingsSummary>
{
    public async Task<OwnerNotificationSettingsSummary> Handle(GetOwnerNotificationSettingsQuery request, CancellationToken cancellationToken)
    {
        var setting = await settings.GetAsync(cancellationToken);
        return new OwnerNotificationSettingsSummary(
            setting.TelegramEnabled,
            setting.ProtectedBotToken is not null,
            setting.BotUserName,
            setting.ChatId is not null,
            setting.PairedUtc,
            setting.ChatId is { } chatId ? ChatIdEnding.Of(chatId) : null,
            setting.Language,
            setting.ChannelState,
            setting.LastSentUtc,
            string.Format(CultureInfo.InvariantCulture, OwnerNotificationRules.QuietHoursFormat, OwnerNotificationRules.QuietStartHour, OwnerNotificationRules.QuietEndHour),
            options.Value.TimeZoneId,
            OwnerNotificationReadiness.CanCarrySecurityAlert(setting, deployment.Value.IsInternet));
    }
}
