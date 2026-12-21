// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Mime;
using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Presentation.Constants;

/// <summary>
/// The vault extension download: the one allowlist of route words (<see cref="Targets"/>, compared ordinally, so only the exact lower
/// case words count and no number or other spelling reaches the enum) and the answer, a zip offered as a file.
/// </summary>
public static class VaultExtensionDownload
{
    public const string MediaType = MediaTypeNames.Application.Zip;
    public const string ChromiumRouteWord = "chromium";
    public const string FirefoxRouteWord = "firefox";

    public static IReadOnlyDictionary<string, VaultExtensionTarget> Targets { get; } =
        new Dictionary<string, VaultExtensionTarget>(StringComparer.Ordinal)
        {
            [ChromiumRouteWord] = VaultExtensionTarget.Chromium,
            [FirefoxRouteWord] = VaultExtensionTarget.Firefox,
        };
}
