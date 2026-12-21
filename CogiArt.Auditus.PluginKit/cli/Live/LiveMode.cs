// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.PluginKit.Cli.Live;

/// <summary>
/// Which function a live run calls on the real channel.
/// </summary>
public enum LiveMode
{
    Check = 0,
    Read = 1,
    ReadOne = 2,
}
