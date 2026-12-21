// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Application.Constants;

/// <summary>
/// The limits of the sign-in halt: after how many rejected passwords in a row Auditus stops contacting the provider, and the
/// separator between the user name and the host in the key of a mailbox.
/// </summary>
public static class SignInHaltDefaults
{
    public const int RejectionLimit = 3;
    public const string KeySeparator = "|";
}
