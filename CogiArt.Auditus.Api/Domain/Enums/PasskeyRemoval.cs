// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Enums;

/// <summary>
/// How the removal of a passkey ended in the repository: removed; no such passkey; or refused because it is the owner's last trusted
/// way in besides the password (an owner without the authenticator app in the internet mode keeps at least one trusted passkey); or
/// refused because the asking session is not active or the credential version moved since the request read it; or refused because the
/// sign-in is being moved to another app.
/// </summary>
public enum PasskeyRemoval
{
    Removed,
    NotFound,
    LastWayIn,
    SessionEnded,
    MoveRunning,
}
