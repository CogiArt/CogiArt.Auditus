// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Enums;

/// <summary>
/// How a passkey step ended: done; refused (the answer did not pass, without saying why); locked by the brake of the passkey way; no
/// owner exists yet; the label is empty, too long or holds a control character; the owner holds the most passkeys allowed; or the
/// passkey (or, for a step-up, any passkey) does not exist; or the removal was announced (restricted session, done after the wait); or
/// the removal was refused because the passkey is the last way in of an owner without the authenticator app; or the asking session
/// no longer counts, answered as without a session; or the passkeys cannot change because the sign-in is being moved to another app.
/// </summary>
public enum PasskeyResult
{
    Done,
    Refused,
    Locked,
    SetupRequired,
    InvalidLabel,
    LimitReached,
    NotFound,
    Announced,
    LastWayIn,
    SessionEnded,
    MoveRunning,
}
