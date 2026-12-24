// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Auditus.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// Signing out everywhere against a request on the real database: the sign-out is held right before its commit, the request is started
/// and has to wait for a row lock, then the sign-out commits and the request goes on.
/// </summary>
internal static class SignOutEverywhereRace
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(20);

    /// <param name="nowUtc">The moment of the sign-out, on the clock of the application under test</param>
    /// <param name="request">The request that runs next to the sign-out</param>
    /// <returns>The answer of the request</returns>
    internal static Task<T> RunAsync<T>(DateTime nowUtc, Func<Task<T>> request) =>
        RunHeldAsync(context => new OwnerSessionRepository(context).RevokeAllAsync(nowUtc, CancellationToken.None), request);

    /// <param name="held">The change that is held right before its commit; it has to commit one transaction</param>
    /// <param name="request">The request that runs next to it and has to wait for a lock of it</param>
    /// <returns>The answer of the request</returns>
    internal static async Task<T> RunHeldAsync<T>(Func<AuditusDbContext, Task> held, Func<Task<T>> request)
    {
        var holding = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var hook = new CommitHookInterceptor
        {
            BeforeCommit = async _ =>
            {
                holding.TrySetResult();
                await release.Task;
            },
        };
        await using var context = new AuditusDbContext(TestDatabase.CreateOptionsBuilder().AddInterceptors(hook).Options);
        var holdingChange = Task.Run(() => held(context));
        await holding.Task.WaitAsync(Patience);
        var running = Task.Run(request);
        try
        {
            await WaitUntilBlockedAsync(running);
        }
        finally
        {
            release.TrySetResult();
        }

        await holdingChange.WaitAsync(Patience);
        return await running.WaitAsync(Patience);
    }

    private static async Task WaitUntilBlockedAsync(Task waiting)
    {
        await using var observer = TestDatabase.CreateContext();
        using var timeout = new CancellationTokenSource(Patience);
        while (await observer.Database.SqlQueryRaw<int>(
                   "SELECT count(*)::int AS \"Value\" FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'")
                   .SingleAsync(timeout.Token) < 1)
        {
            waiting.IsCompleted.ShouldBeFalse("the request ended without waiting for the lock");
            await Task.Delay(PollInterval, timeout.Token);
        }
    }
}
