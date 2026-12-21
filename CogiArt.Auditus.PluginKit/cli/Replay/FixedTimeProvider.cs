// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.PluginKit.Cli.Replay;

/// <summary>
/// A clock that always shows the time of the recording, so <c>ctx.nowUtc</c> is the recorded time.
/// </summary>
/// <param name="now">The time to show, Kind Utc</param>
public sealed class FixedTimeProvider(DateTime now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => new(now);
}
