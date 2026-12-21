// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.ChannelPlugins;
using CogiArt.Auditus.Api.Infrastructure.ChannelPlugins;
using Shouldly;
using static CogiArt.Auditus.Tests.ChannelPlugins.PluginSandboxFixture;

namespace CogiArt.Auditus.Tests.ChannelPlugins;

/// <summary>
/// The process-wide run limits: at most <see cref="ChannelPluginLimits.MaxConcurrentRuns"/> runs execute at once, a waiting run
/// respects cancellation and its waiting is not script time, and while <see cref="ChannelPluginLimits.MaxAbandonedRuns"/> abandoned runs
/// are still alive new runs end as unavailable without running.
/// </summary>
[TestFixture]
[NonParallelizable]
public class PluginSandboxConcurrencyTests
{
    private const string CallingScript = "ctx.call('item', { path: { id: '1' } }); return { userId: 'u' };";

    [Test]
    public async Task A_run_beyond_the_limit_waits_cancellably_and_its_wait_is_not_script_time()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var transport = new GatedHandler(gate.Task);
        using var clients = new StandalonePluginHttpClientFactory(transport);
        var runner = Runner(clients);
        var input = Input(Module(CallingScript));

        var running = Enumerable.Range(0, ChannelPluginLimits.MaxConcurrentRuns)
            .Select(_ => runner.CheckAsync(input, CancellationToken.None))
            .ToList();
        await WaitForAsync(() => transport.Count == ChannelPluginLimits.MaxConcurrentRuns);
        using (var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(300)))
        {
            await Should.ThrowAsync<OperationCanceledException>(() => runner.CheckAsync(input, cancellation.Token));
        }

        transport.Count.ShouldBe(ChannelPluginLimits.MaxConcurrentRuns);
        var waiting = runner.CheckAsync(input, CancellationToken.None);
        await Task.Delay(FastOptions.ScriptTime * 2);
        gate.SetResult();

        (await waiting).Outcome.ShouldBe(PluginRunOutcome.Ok);
        foreach (var run in running)
        {
            (await run).Outcome.ShouldBe(PluginRunOutcome.Ok);
        }
    }

    [Test]
    public async Task New_runs_are_refused_while_too_many_abandoned_runs_are_alive()
    {
        using var stuck = new ManualResetEventSlim();
        using var blocking = new PluginReplayHandler(_ =>
        {
            stuck.Wait();
            return PluginReplayHandler.Json("{}");
        });
        using var blockingClients = new StandalonePluginHttpClientFactory(blocking);
        using var normal = new PluginReplayHandler(_ => PluginReplayHandler.Json("{}"));
        using var normalClients = new StandalonePluginHttpClientFactory(normal);
        var shortRun = FastOptions with { WallTime = TimeSpan.FromMilliseconds(200), AbandonGrace = TimeSpan.FromMilliseconds(200) };
        var input = Input(Module(CallingScript));
        try
        {
            for (var index = 0; index < ChannelPluginLimits.MaxAbandonedRuns; index++)
            {
                (await Runner(blockingClients, shortRun).CheckAsync(input, CancellationToken.None)).Outcome.ShouldBe(PluginRunOutcome.TimeLimit);
            }

            (await Runner(normalClients).CheckAsync(input, CancellationToken.None)).Outcome.ShouldBe(PluginRunOutcome.Unavailable);
            normal.Requests.ShouldBeEmpty();
        }
        finally
        {
            stuck.Set();
        }

        await WaitForAsync(async () => (await Runner(normalClients).CheckAsync(input, CancellationToken.None)).Outcome == PluginRunOutcome.Ok);
    }

    private static Task WaitForAsync(Func<bool> condition) => WaitForAsync(() => Task.FromResult(condition()));

    private static async Task WaitForAsync(Func<Task<bool>> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!await condition())
        {
            DateTime.UtcNow.ShouldBeLessThan(deadline);
            await Task.Delay(50);
        }
    }

    private sealed class GatedHandler(Task gate) : HttpMessageHandler
    {
        private int _count;

        internal int Count => Volatile.Read(ref _count);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _count);
            await gate.WaitAsync(cancellationToken);
            return PluginReplayHandler.Json("{}");
        }
    }
}
