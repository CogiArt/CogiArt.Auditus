// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Auditus.Tests.Api;
using Shouldly;

namespace CogiArt.Auditus.Tests.Infrastructure;

/// <summary>
/// The anonymous health route asks the database at most once per <see cref="DatabaseHealthCache.FreshForSeconds"/> seconds: within that
/// time every caller, also a parallel one, gets the last answer, so a flood of anonymous calls cannot open a connection each.
/// </summary>
[TestFixture]
public class DatabaseHealthCacheTests
{
    private const int ParallelCallers = 20;

    private AdjustableTimeProvider _time = null!;
    private DatabaseHealthCache _cache = null!;
    private int _probes;

    [SetUp]
    public void SetUp()
    {
        _time = new AdjustableTimeProvider(new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.Zero));
        _cache = new DatabaseHealthCache(_time);
        _probes = 0;
    }

    [Test]
    public async Task A_second_call_within_the_fresh_time_reuses_the_answer()
    {
        (await _cache.GetAsync(Probe(true), CancellationToken.None)).ShouldBeTrue();
        _time.Advance(TimeSpan.FromSeconds(DatabaseHealthCache.FreshForSeconds) - TimeSpan.FromMilliseconds(1));

        (await _cache.GetAsync(Probe(false), CancellationToken.None)).ShouldBeTrue();

        _probes.ShouldBe(1);
    }

    [Test]
    public async Task After_the_fresh_time_the_database_is_asked_again()
    {
        await _cache.GetAsync(Probe(true), CancellationToken.None);
        _time.Advance(TimeSpan.FromSeconds(DatabaseHealthCache.FreshForSeconds));

        (await _cache.GetAsync(Probe(false), CancellationToken.None)).ShouldBeFalse();

        _probes.ShouldBe(2);
    }

    [Test]
    public async Task Parallel_callers_share_one_probe()
    {
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        Func<CancellationToken, Task<bool>> slowProbe = _ =>
        {
            Interlocked.Increment(ref _probes);
            return release.Task;
        };

        var callers = Enumerable.Range(0, ParallelCallers).Select(_ => _cache.GetAsync(slowProbe, CancellationToken.None)).ToList();
        release.SetResult(true);
        var answers = await Task.WhenAll(callers);

        answers.ShouldAllBe(answer => answer);
        _probes.ShouldBe(1);
    }

    private Func<CancellationToken, Task<bool>> Probe(bool reachable) => _ =>
    {
        Interlocked.Increment(ref _probes);
        return Task.FromResult(reachable);
    };
}
