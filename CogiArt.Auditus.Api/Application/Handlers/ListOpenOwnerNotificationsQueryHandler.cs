// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Application.Queries;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Options;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Reads what the owner is told about right now: the open situations that are due, grouped by kind (count, oldest due time, whether
/// a message already named all of them), the channel state, whether Telegram is set up and on, whether the quiet hours run, and the
/// earliest time the schedule lets a message go (null when it may go now), and whether a security alert would reach the owner. Security
/// alerts themselves are no situation: they never appear in the groups (bell, assistant and greeting do not see the sign-in log). No key,
/// id or name leaves this handler.
/// </summary>
/// <param name="events">Lists the open situations</param>
/// <param name="settings">Reads the channel state and the dispatch times</param>
/// <param name="clock">Names now in UTC and on the installation's wall clock</param>
/// <param name="deployment">Whether the installation runs in the internet mode (decides whether the switch can silence a security alert)</param>
public sealed class ListOpenOwnerNotificationsQueryHandler(
    IOwnerNotificationEventRepository events,
    IOwnerNotificationSettingsRepository settings,
    IAuditusClock clock,
    IOptions<DeploymentOptions> deployment)
    : IRequestHandler<ListOpenOwnerNotificationsQuery, OwnerNotificationOverview>
{
    public async Task<OwnerNotificationOverview> Handle(ListOpenOwnerNotificationsQuery request, CancellationToken cancellationToken)
    {
        var nowUtc = clock.UtcNow;
        var localNow = clock.LocalNow;
        var setting = await settings.GetAsync(cancellationToken);
        var groups = (await events.ListOpenAsync(cancellationToken))
            .Where(row => row.DueUtc <= nowUtc && !OwnerNotificationKindRules.IsSecurityAlert(row.Kind))
            .GroupBy(row => row.Kind)
            .OrderBy(group => group.Key)
            .Select(group => new OwnerNotificationGroup(
                group.Key, group.Count(), group.Min(row => row.DueUtc), group.All(row => row.ReportedUtc is not null)))
            .ToList();

        return new OwnerNotificationOverview(
            groups,
            setting.ChannelState,
            OwnerNotificationReadiness.IsConfigured(setting),
            OwnerNotificationReadiness.CanCarrySecurityAlert(setting, deployment.Value.IsInternet),
            OwnerNotificationSchedule.IsQuiet(TimeOnly.FromDateTime(localNow), OwnerNotificationRules.QuietStartHour, OwnerNotificationRules.QuietEndHour),
            OwnerNotificationSchedule.NextAllowedUtc(
                nowUtc,
                localNow,
                setting.LastSentUtc,
                setting.NextAttemptUtc,
                OwnerNotificationRules.QuietStartHour,
                OwnerNotificationRules.QuietEndHour,
                OwnerNotificationRules.MinHoursBetweenMessages));
    }
}
