// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.PluginKit.Cli.Replay;

/// <summary>
/// The outcome of playing one recording: every difference between what the recording expects and what the server's runner did.
/// </summary>
/// <param name="Differences">One sentence per difference; empty when the recording passed</param>
public sealed record ReplayResult(IReadOnlyList<string> Differences)
{
    public bool Passed => Differences.Count == 0;
}
