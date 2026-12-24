// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Enums;

/// <summary>
/// How taking the sign-in back ended: the owner was removed and the setup is open again; it was done before and only the marker file is
/// left; there is nothing to take back; the old setup code file could not be deleted; or the marker file exists and names no number, so
/// it could not be used up. The last three changed nothing.
/// </summary>
public enum OwnerMoveBack
{
    Done,
    DoneBefore,
    NothingToTakeBack,
    SetupCodeKept,
    MarkerUnreadable,
}
