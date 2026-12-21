// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// The result of delivering one message to the owner.
/// </summary>
/// <param name="Outcome">How the call ended</param>
/// <param name="RetryAfterSeconds">The wait the service asked for after a flood answer, otherwise null</param>
public sealed record OwnerNotificationDelivery(OwnerNotificationDeliveryOutcome Outcome, int? RetryAfterSeconds);
