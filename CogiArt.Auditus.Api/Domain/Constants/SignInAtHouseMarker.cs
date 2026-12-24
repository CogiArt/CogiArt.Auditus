// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Constants;

/// <summary>
/// The file that says outside the database that another app handles the sign-in of this installation.
/// </summary>
public static class SignInAtHouseMarker
{
    /// <summary>Fixed: every later version and the server's tools look at exactly this path.</summary>
    public const string FilePath = "/etc/auditus/sign-in-at-house";
}
