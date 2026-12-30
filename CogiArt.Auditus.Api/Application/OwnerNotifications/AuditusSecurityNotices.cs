// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Common.Api.Core.Notices;

namespace CogiArt.Auditus.Api.Application.OwnerNotifications;

/// <summary>
/// Takes the library's security notices: each is stored at once together with its open security alert and, for the kinds of
/// <see cref="SignInNoticeRows"/>, its row of the sign-in log, and the dispatcher sends it. An
/// id that is stored already changes nothing. <see cref="OwnerSecurityNoticeKind.AppConnected"/> is not stored: the sign-in log already
/// makes an alert of every connected app, and the owner is not told twice. A kind without a text is one Auditus is never told, such as
/// one only the house raises; it is not stored either.
/// </summary>
/// <param name="alerts">Stores the notice and its alert</param>
public sealed class AuditusSecurityNotices(ISecurityAlertRepository alerts) : IOwnerSecurityNotices
{
    public Task NoticeAsync(Guid id, OwnerSecurityNoticeKind kind, string name, DateTime occurredUtc)
    {
        if (kind == OwnerSecurityNoticeKind.AppConnected || !SecurityNoticeTemplateTexts.Kinds.Contains(kind))
        {
            return Task.CompletedTask;
        }

        var notice = new OwnerSecurityNotice { Id = id, Kind = kind, Name = OutsideName.Clean(name), OccurredUtc = occurredUtc };
        var alert = new OwnerNotificationEvent
        {
            Id = Guid.NewGuid(),
            Kind = OwnerNotificationKind.Security,
            SubjectKey = SecurityAlertKey.For(notice),
            ConditionSinceUtc = occurredUtc,
            DueUtc = occurredUtc,
        };
        return alerts.AddNoticeAsync(notice, alert, SignInNoticeRows.For(notice), CancellationToken.None);
    }
}
