// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Tests.Infrastructure;

/// <summary>
/// Moves a <see cref="ManualTimeProvider"/> in steps until a task ends, giving the code under test a short real moment after each
/// step, and returns the fake time that passed. A test asserts a limit with it instead of comparing two constants. On a loaded machine
/// the code under test may start its next limit one step late, so the passed time is asserted as a range; a test that needs the
/// exact moment waits with <see cref="TimersCreatedAsync"/> instead.
/// </summary>
internal static class FakeTimeSteps
{
    private const int RealPauseMilliseconds = 20;
    private static readonly TimeSpan TimerPatience = TimeSpan.FromSeconds(30);

    /// <summary>Waits until the code under test created this many timers through the clock, so the limits behind them run.</summary>
    internal static async Task TimersCreatedAsync(ManualTimeProvider clock, int count)
    {
        using var timeout = new CancellationTokenSource(TimerPatience);
        while (clock.TimersCreated < count)
        {
            await Task.Delay(1, timeout.Token);
        }
    }

    internal static async Task<TimeSpan> AdvanceUntilDoneAsync(ManualTimeProvider clock, Task task, TimeSpan step, int maxSteps)
    {
        var elapsed = TimeSpan.Zero;
        await Task.Delay(RealPauseMilliseconds);
        for (var index = 0; index < maxSteps && !task.IsCompleted; index++)
        {
            clock.Advance(step);
            elapsed += step;
            await Task.Delay(RealPauseMilliseconds);
        }

        if (!task.IsCompleted)
        {
            throw new TimeoutException($"The task did not end within {maxSteps} steps of fake time.");
        }

        return elapsed;
    }
}
