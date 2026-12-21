// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Enums;

/// <summary>
/// The browser family a packed vault extension is built for: Chromium (Chrome, Edge, Opera and the other Chromium browsers, background
/// as a service worker) or Firefox (background as an event page).
/// </summary>
public enum VaultExtensionTarget
{
    Chromium,
    Firefox,
}
