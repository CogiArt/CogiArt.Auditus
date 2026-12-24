// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Domain.Models;

/// <summary>
/// The marker file as it was read once.
/// </summary>
/// <param name="State">What the file says</param>
/// <param name="Number">The number of the move; set exactly when the state is <see cref="MoveMarkerState.Valid"/></param>
public sealed record MoveMarker(MoveMarkerState State, Guid? Number)
{
    public static readonly MoveMarker Absent = new(MoveMarkerState.Absent, null);

    public static readonly MoveMarker Invalid = new(MoveMarkerState.Invalid, null);

    /// <param name="number">The number the file names</param>
    public static MoveMarker Of(Guid number) => new(MoveMarkerState.Valid, number);
}
