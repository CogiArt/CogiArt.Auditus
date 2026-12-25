// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Enums;

/// <summary>
/// How a session was signed in. <c>Password</c> is the password alone (the design calls it <c>LocalPassword</c>; only possible in the
/// local mode while no authenticator is set up); <c>PasswordTotp</c> the password with an authenticator code; <c>PasswordRecoveryCode</c>
/// the password with a one-time recovery code; <c>Passkey</c> a passkey of the owner (internet mode only); <c>House</c> a sign-in at the
/// app that handles the sign-in of this installation: such a session is derived from the one there; <c>EmergencyLink</c> a link root made on the
/// server for when that app does not answer, and nothing opens such a session yet. Stored as a small
/// integer (<c>deploy/install-release.sh</c> names the numbers of <c>House</c> and <c>EmergencyLink</c>): append new values at the end, never renumber.
/// </summary>
public enum OwnerAuthMethod : short
{
    Password = 0,
    PasswordTotp = 1,
    PasswordRecoveryCode = 2,
    Passkey = 3,
    House = 4,
    EmergencyLink = 5,
}
