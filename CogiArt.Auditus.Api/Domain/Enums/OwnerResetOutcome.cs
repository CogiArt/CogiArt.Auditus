// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Enums;

/// <summary>
/// What a reset of every way in did: removed the owner, found none (every lock is lifted all the same), or refused because another app
/// handles the sign-in of this installation (nothing changed).
/// </summary>
public enum OwnerResetOutcome
{
    Removed,
    NoOwner,
    SignInElsewhere,
}
