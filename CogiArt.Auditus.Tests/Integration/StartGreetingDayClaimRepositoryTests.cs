// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Infrastructure.Repositories;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// The claim of the day's full start greeting in the database: once per day, also across a new context (a restart of Auditus) and
/// among simultaneous requests; given back only for the day it names; a new day can be claimed again.
/// </summary>
[TestFixture]
public class StartGreetingDayClaimRepositoryTests
{
    private const int Contenders = 16;

    private static readonly DateOnly Day = new(2026, 12, 13);

    [SetUp]
    public async Task SetUp() => await TestDatabase.ResetAsync();

    [Test]
    public async Task The_full_greeting_is_claimed_once_per_day_also_after_a_restart()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            (await new StartGreetingDayClaimRepository(context).TryClaimFullAsync(Day, CancellationToken.None)).ShouldBeTrue();
            (await new StartGreetingDayClaimRepository(context).TryClaimFullAsync(Day, CancellationToken.None)).ShouldBeFalse();
        }

        await using (var restarted = TestDatabase.CreateContext())
        {
            (await new StartGreetingDayClaimRepository(restarted).TryClaimFullAsync(Day, CancellationToken.None)).ShouldBeFalse();
            (await new StartGreetingDayClaimRepository(restarted).TryClaimFullAsync(Day.AddDays(1), CancellationToken.None)).ShouldBeTrue();
        }
    }

    [Test]
    public async Task A_claim_given_back_can_be_taken_again_and_giving_back_another_day_changes_nothing()
    {
        await using var context = TestDatabase.CreateContext();
        var claim = new StartGreetingDayClaimRepository(context);
        (await claim.TryClaimFullAsync(Day, CancellationToken.None)).ShouldBeTrue();

        await claim.ReleaseFullAsync(Day.AddDays(-1));
        (await claim.TryClaimFullAsync(Day, CancellationToken.None)).ShouldBeFalse();

        await claim.ReleaseFullAsync(Day);
        (await claim.TryClaimFullAsync(Day, CancellationToken.None)).ShouldBeTrue();
    }

    [Test]
    public async Task Of_simultaneous_requests_exactly_one_gets_the_full_greeting()
    {
        var claims = Enumerable.Range(0, Contenders)
            .Select(_ => Task.Run(async () =>
            {
                await using var context = TestDatabase.CreateContext();
                return await new StartGreetingDayClaimRepository(context).TryClaimFullAsync(Day, CancellationToken.None);
            }))
            .ToList();

        (await Task.WhenAll(claims)).Count(claimed => claimed).ShouldBe(1);
    }
}
