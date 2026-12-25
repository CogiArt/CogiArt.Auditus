// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Enums;

/// <summary>
/// Why a move of the sign-in cannot begin: no owner exists; the own door is closed by another mark; a change announced on the recovery way
/// is still open; a passkey is still in its wait; a session of the recovery way is active; the internet mode has no authenticator app set
/// up; an emergency link is still open; this release opens no session with an emergency link; the other app did not confirm the connection just now; or the marker file is
/// there already.
/// </summary>
public enum OwnerMoveRefusal
{
    NoOwner,
    DoorClosed,
    ChangeAnnounced,
    PasskeyWaiting,
    RecoverySessionActive,
    AuthenticatorMissing,
    NoEmergencyLink,
    NotConnected,
    MarkerPresent,
    EmergencyLinkOpen,
}
