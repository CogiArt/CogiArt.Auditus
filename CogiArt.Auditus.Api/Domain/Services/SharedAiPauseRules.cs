// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Common.Api.AppLink.SignIn;

namespace CogiArt.Auditus.Api.Domain.Services;

/// <summary>Why the chosen model is not used now. The one rule behind status, notification, model and readiness.</summary>
public static class SharedAiPauseRules
{
    /// <param name="choice">The stored choice</param>
    /// <param name="locked">The IT locked the AI providers</param>
    /// <param name="pairedLinkId">The usable link to the other app, or null</param>
    /// <param name="now">The time now</param>
    public static SharedAiPause Effective(SharedAiSelection choice, bool locked, Guid? pairedLinkId, DateTime now) =>
        choice.Pause != SharedAiPause.None ? choice.Pause
        : locked ? SharedAiPause.Locked
        : pairedLinkId != choice.LinkId ? SharedAiPause.NotPaired
        : !SignInLimits.IsWithin(choice.ConfirmedUtc, now, SignInLimits.OfflineGrace) ? SharedAiPause.Unconfirmed
        : SharedAiPause.None;
}
