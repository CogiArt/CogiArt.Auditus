// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Enums;

/// <summary>
/// The outcome of removing a channel plugin: removed, not installed, or kept because accounts still use it.
/// </summary>
public enum ChannelPluginRemoveResult
{
    Removed = 0,
    NotFound = 1,
    InUse = 2,
}
