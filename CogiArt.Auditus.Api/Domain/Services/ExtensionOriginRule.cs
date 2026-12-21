// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;

namespace CogiArt.Auditus.Api.Domain.Services;

/// <summary>
/// The two shapes of a browser-extension origin the vault accepts, nothing before or after: <c>chrome-extension://</c> followed by
/// exactly 32 letters a to p (the form Chromium-based browsers such as Chrome, Edge and Opera give every extension id), or
/// <c>moz-extension://</c> followed by a lowercase UUID in the 8-4-4-4-12 hex form (the per-install address Firefox gives an add-on;
/// random per profile and install, so a Firefox device is bound to one installation). A web page can never send such an
/// <c>Origin</c> header, so the pairing route and the device token are bound to it.
/// </summary>
public static partial class ExtensionOriginRule
{
    /// <param name="origin">The value of the request's <c>Origin</c> header, or null</param>
    public static bool IsExtensionOrigin(string? origin) => origin is not null && Pattern().IsMatch(origin);

    [GeneratedRegex(
        @"\A(?:chrome-extension://[a-p]{32}|moz-extension://[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12})\z",
        RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();
}
