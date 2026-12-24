// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Enums;

/// <summary>
/// What the marker file on the server says: there is none; it names the number of a move; or it exists and names none (unreadable, empty,
/// a dead link, a folder or any other text).
/// </summary>
public enum MoveMarkerState
{
    Absent,
    Valid,
    Invalid,
}
