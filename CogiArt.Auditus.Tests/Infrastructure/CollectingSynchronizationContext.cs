// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;

namespace CogiArt.Auditus.Tests.Infrastructure;

/// <summary>
/// A synchronization context that only collects what is posted to it, so a test decides when a suspended call goes on. A call
/// started through <see cref="Enter{T}"/> captures it; the test's own awaits do not.
/// </summary>
internal sealed class CollectingSynchronizationContext : SynchronizationContext
{
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(10);
    private const int PauseMilliseconds = 10;

    private readonly ConcurrentQueue<(SendOrPostCallback Callback, object? State)> _posted = new();

    internal bool HasPending => !_posted.IsEmpty;

    public override void Post(SendOrPostCallback d, object? state) => _posted.Enqueue((d, state));

    internal T Enter<T>(Func<T> call)
    {
        var previous = Current;
        SetSynchronizationContext(this);
        try
        {
            return call();
        }
        finally
        {
            SetSynchronizationContext(previous);
        }
    }

    internal void RunPending()
    {
        while (_posted.TryDequeue(out var posted))
        {
            Enter(() =>
            {
                posted.Callback(posted.State);
                return true;
            });
        }
    }

    /// <summary>Repeats <paramref name="step"/> until <paramref name="done"/> holds, for at most a fixed real time.</summary>
    internal static async Task WaitUntilAsync(Func<bool> done, Action step)
    {
        var deadline = DateTime.UtcNow + WaitLimit;
        while (!done())
        {
            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException("The expected state was not reached in time.");
            }

            step();
            await Task.Delay(PauseMilliseconds);
        }
    }
}
