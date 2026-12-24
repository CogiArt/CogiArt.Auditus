// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Enums;

/// <summary>
/// Why the number of a move can never be used again: the move was aborted, or the sign-in was taken back. Stored as a small integer:
/// append new values at the end, never renumber.
/// </summary>
public enum OwnerMoveEnd : short
{
    Aborted = 0,
    MovedBack = 1,
}
