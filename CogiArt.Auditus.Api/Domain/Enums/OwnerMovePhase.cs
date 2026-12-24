// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Enums;

/// <summary>
/// Where the sign-in of this installation stands: here; being moved to another app; handled by another app; or closed by a mark this
/// version does not know.
/// </summary>
public enum OwnerMovePhase
{
    None,
    Running,
    Moved,
    Unknown,
}
