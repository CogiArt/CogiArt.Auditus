// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Enums;

/// <summary>Why the chosen model of the other app is not used. Stored as its number: never reorder or renumber.
/// <see cref="Locked"/> is never stored; it follows from the IT lock while that is on.</summary>
public enum SharedAiPause : short
{
    None = 0,
    NotPaired = 1,
    Revoked = 2,
    NotGranted = 3,
    ProviderGone = 4,
    Changed = 5,
    Locked = 6,
}
