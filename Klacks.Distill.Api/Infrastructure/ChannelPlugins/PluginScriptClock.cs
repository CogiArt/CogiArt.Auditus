// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Jint;
using Klacks.Distill.Api.Domain.ChannelPlugins;

namespace Klacks.Distill.Api.Infrastructure.ChannelPlugins;

/// <summary>
/// The script-time constraint of one run: a stopwatch that the host pauses while a <c>ctx.call</c> waits for the network, so network
/// waits never count as script time. It also carries the run's latched end: once the host ended the run, every further check throws
/// that end again, so a script can never continue after it. Jint's own resets do not restart it.
/// </summary>
/// <param name="limit">The script time of the run</param>
internal sealed class PluginScriptClock(TimeSpan limit) : Constraint
{
    private readonly Stopwatch _watch = new();

    internal PluginRunEndedException? Ended { get; private set; }

    internal TimeSpan Elapsed => _watch.Elapsed;

    internal void Start() => _watch.Start();

    internal void Pause() => _watch.Stop();

    internal void Resume() => _watch.Start();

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
    }

    public override void Reset()
    {
    }
}
