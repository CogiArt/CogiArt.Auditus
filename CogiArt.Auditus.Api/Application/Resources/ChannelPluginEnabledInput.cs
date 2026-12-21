// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// The body of switching a channel plugin on or off.
/// </summary>
public sealed class ChannelPluginEnabledInput
{
    public bool Enabled { get; set; }
}
