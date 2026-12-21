// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Enums;

/// <summary>
/// The outcome of adding a channel plugin account: added, refused because the same channel user is already connected through that
/// plugin, or refused because the plugin is not installed or is disabled.
/// </summary>
public enum PluginAccountAddResult
{
    Added = 0,
    Exists = 1,
    PluginMissing = 2,
}
