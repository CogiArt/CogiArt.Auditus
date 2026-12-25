// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Domain.Services;

/// <summary>
/// The one place that answers whether a session can never be confirmed: one that is restricted to the recovery way and was not signed in
/// here (from the sign-in at another app, or with an emergency link). The step-up refuses it, and a refusal for a missing confirmation
/// says that it is restricted instead of asking for one.
/// </summary>
public static class SessionConfirmation
{
    /// <param name="recoveryRestricted">Whether the session is restricted to the recovery way</param>
    /// <param name="sessionAuthMethod">How the session was opened</param>
    public static bool IsImpossible(bool recoveryRestricted, OwnerAuthMethod sessionAuthMethod) =>
        recoveryRestricted && sessionAuthMethod is OwnerAuthMethod.House or OwnerAuthMethod.EmergencyLink;
}
