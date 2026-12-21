// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Enums;

/// <summary>
/// How the owner's removal of a paired browser from the list ended: only a revoked browser can be removed.
/// </summary>
public enum RemoveVaultDeviceResult
{
    Removed,
    StillActive,
    NotFound,
}
