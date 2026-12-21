// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.OwnerNotifications;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// The notification channel of a test: it keeps the texts it was asked to deliver and answers with what the test scripts, by
/// default a delivered message.
/// </summary>
internal sealed class ScriptedOwnerNotificationChannel : IOwnerNotificationChannel
{
    public List<string> Texts { get; } = [];

    public Func<CancellationToken, Task<OwnerNotificationDelivery>> Answer { get; set; } =
        _ => Task.FromResult(new OwnerNotificationDelivery(OwnerNotificationDeliveryOutcome.Delivered, null));

    public Task<OwnerNotificationDelivery> DeliverAsync(OwnerNotificationText text, CancellationToken cancellationToken)
    {
        Texts.Add(text.Value);
        return Answer(cancellationToken);
    }
}
