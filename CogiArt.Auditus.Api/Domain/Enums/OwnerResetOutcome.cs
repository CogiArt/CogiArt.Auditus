// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Enums;

/// <summary>
/// What a reset did: removed the owner; ended every access and kept the owner row, because another app handles the sign-in; found no
/// owner (every lock is lifted all the same); or refused and changed nothing.
/// </summary>
public enum OwnerResetOutcome
{
    Removed,
    AccessEnded,
    NoOwner,
    Refused,
}
