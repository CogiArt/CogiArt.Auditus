// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Assistant.Greeting;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// The in-memory count of the start greeting's model calls per installation day.
/// </summary>
[TestFixture]
public class StartGreetingDayLedgerTests
{
    private static readonly DateOnly Day = new(2026, 12, 3);

    [Test]
    public void The_model_calls_of_a_day_are_limited_and_a_new_day_starts_over()
    {
        var ledger = new StartGreetingDayLedger();

        for (var call = 0; call < StartGreetingDefaults.MaxModelCallsPerDay; call++)
        {
            ledger.TryReserveModelCall(Day).ShouldBeTrue();
        }

        ledger.TryReserveModelCall(Day).ShouldBeFalse();
        ledger.TryReserveModelCall(Day.AddDays(1)).ShouldBeTrue();
    }
}
