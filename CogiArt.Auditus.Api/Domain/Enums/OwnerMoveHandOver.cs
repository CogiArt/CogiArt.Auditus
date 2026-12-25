// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Enums;

/// <summary>
/// How handing the sign-in over ended: it is handed over, now or before; this number cannot be handed over (no such move, a used number
/// or no marker file that names it); this release opens no session with an emergency link; or the other app did not confirm the connection
/// just now. All but the first changed nothing.
/// </summary>
public enum OwnerMoveHandOver
{
    Done,
    NotThisMove,
    NoEmergencyLink,
    HouseNotConfirmed,
}
