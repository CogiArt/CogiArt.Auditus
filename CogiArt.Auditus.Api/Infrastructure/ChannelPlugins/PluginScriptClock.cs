// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Jint;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;

namespace CogiArt.Auditus.Api.Infrastructure.ChannelPlugins;

/// <summary>
/// The script-time and memory constraint of one run. Time is a stopwatch and memory the bytes the run's thread allocated (as Jint's own
/// memory limit counts them: allocations, not what is still alive); the host pauses both while a <c>ctx.call</c> waits for the network
/// and hands the answer to the script, so network waits and the host's parsing never count against the script. It also carries the
/// run's latched end: once the host ended the run, every further check throws that end again, so a script can never continue after
/// it. Jint's own resets do not restart it.
/// </summary>
/// <param name="limit">The script time of the run</param>
/// <param name="memoryBytes">The bytes the script may allocate</param>
internal sealed class PluginScriptClock(TimeSpan limit, long memoryBytes) : Constraint
{
    private readonly Stopwatch _watch = new();
    private long _baseline;
    private long _pausedAt;
    private long _excluded;
    private bool _paused;

    internal PluginRunEndedException? Ended { get; private set; }

    internal TimeSpan Elapsed => _watch.Elapsed;

    internal void Start()
    {
        _baseline = GC.GetAllocatedBytesForCurrentThread();
        _watch.Start();
    }

    internal void Pause()
    {
        _watch.Stop();
        _pausedAt = GC.GetAllocatedBytesForCurrentThread();
        _paused = true;
    }

    internal void Resume()
    {
        _excluded += GC.GetAllocatedBytesForCurrentThread() - _pausedAt;
        _paused = false;
        _watch.Start();
    }

    /// <summary>
    /// Latches the end (the first one wins) and returns it to be thrown.
    /// </summary>
    /// <param name="end">The end</param>
    internal PluginRunEndedException End(PluginRunEndedException end)
    {
        Ended ??= end;
        return Ended;
    }

    public override void Check()
    {
        if (Ended is { } ended)
        {
            throw ended;
        }

        if (_watch.Elapsed > limit)
        {
            throw End(new PluginRunEndedException(PluginRunOutcome.TimeLimit));
        }

        if (!_paused && GC.GetAllocatedBytesForCurrentThread() - _baseline - _excluded > memoryBytes)
        {
            throw End(new PluginRunEndedException(PluginRunOutcome.Failed));
        }
    }

    public override void Reset()
    {
    }
}
