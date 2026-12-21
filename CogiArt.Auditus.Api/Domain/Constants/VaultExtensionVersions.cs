// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Constants;

/// <summary>
/// The version words of the vault browser extension: the oldest extension version this server still serves on its device-token routes
/// (<see cref="MinimumSupported"/>, kept at or below the version in <c>CogiArt.Auditus.Extension/package.json</c> by a guard test), the
/// highest number one part may have (a Chromium manifest allows 65535) and the longest stored version (<c>65535.65535.65535</c>).
/// </summary>
public static class VaultExtensionVersions
{
    public const string MinimumSupported = "0.2.1";
    public const int MaxPartValue = 65535;
    public const int MaxLength = 17;
}
