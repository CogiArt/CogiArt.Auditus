// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.ChannelPlugins;

namespace CogiArt.Auditus.Api.Infrastructure.ChannelPlugins;

/// <summary>
/// The limits of one plugin run (design section 3) and the note sink of the command-line kit. <see cref="Default"/> holds the design
/// values; tests may lower them.
/// </summary>
/// <param name="ScriptTime">Script time, network waits not counted</param>
/// <param name="WallTime">The whole run at most, network waits included</param>
/// <param name="MemoryBytes">What the script may allocate (allocations of the run's thread, the host's work excluded); Jint's own limit, which
/// also charges string concatenations, is twice this</param>
/// <param name="MaxRecursion">The deepest script call stack</param>
/// <param name="RegexTimeout">The longest one regular expression may run</param>
/// <param name="MaxCalls">The most <c>ctx.call</c> of one run</param>
/// <param name="MaxArrayLength">The longest array a script may create</param>
/// <param name="MaxStringChars">The longest string <c>repeat</c>, <c>padStart</c>, <c>padEnd</c>, <c>join</c> and the other bounded built-ins may build, and the longest input of those whose result can be many times their input</param>
/// <param name="StackBytes">The stack of the run's own thread</param>
/// <param name="NoteSink">Receives the codes of <c>ctx.note</c> (the kit's dev runner); null drops them</param>
public sealed record ChannelPluginRunOptions(
    TimeSpan ScriptTime,
    TimeSpan WallTime,
    long MemoryBytes,
    int MaxRecursion,
    TimeSpan RegexTimeout,
    int MaxCalls,
    uint MaxArrayLength,
    int MaxStringChars,
    int StackBytes,
    Action<string>? NoteSink = null)
{
    public const int DefaultWallSeconds = 120;
    public const uint DefaultMaxArrayLength = 100_000;
    public const int DefaultMaxStringChars = 256 * 1024;
    public const int DefaultStackBytes = 16 * 1024 * 1024;
    public const int DefaultAbandonGraceSeconds = 5;

    /// <summary>
    /// How long past <see cref="WallTime"/> the host waits for a run's thread before it abandons it.
    /// </summary>
    public TimeSpan AbandonGrace { get; init; } = TimeSpan.FromSeconds(DefaultAbandonGraceSeconds);

    public static ChannelPluginRunOptions Default { get; } = new(
        TimeSpan.FromMilliseconds(ChannelPluginLimits.ScriptTimeMilliseconds),
        TimeSpan.FromSeconds(DefaultWallSeconds),
        ChannelPluginLimits.ScriptMemoryBytes,
        ChannelPluginLimits.MaxRecursion,
        TimeSpan.FromMilliseconds(ChannelPluginLimits.RegexTimeoutMilliseconds),
        ChannelPluginLimits.MaxCalls,
        DefaultMaxArrayLength,
        DefaultMaxStringChars,
        DefaultStackBytes);
}
