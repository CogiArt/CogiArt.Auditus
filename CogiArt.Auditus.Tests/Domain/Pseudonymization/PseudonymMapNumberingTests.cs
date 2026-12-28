// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Mcp;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Services.Assistant.Pseudonymization;
using CogiArt.Auditus.Tests.Api;
using Shouldly;

namespace CogiArt.Auditus.Tests.Domain.Pseudonymization;

/// <summary>
/// Where the numbers of a map begin: a map of a turn begins at 1, a map of an MCP token at a random place and counts round the four
/// digits, so that how full it is stays a matter of how many numbers it gave out.
/// </summary>
[TestFixture]
public class PseudonymMapNumberingTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 3, 9, 0, 0, TimeSpan.Zero);

    [Test]
    public void A_map_without_a_start_begins_at_one()
    {
        new PseudonymMap().TokenFor(PseudonymKind.Name, "Vera Testname").ShouldBe("NAME-0001");
    }

    [Test]
    public void Numbers_count_round_the_four_digits_and_stay_restorable()
    {
        var map = new PseudonymMap(PseudonymDefaults.MaxOrdinal - 1);

        var tokens = new[] { "a", "b", "c" }.Select(value => map.TokenFor(PseudonymKind.Mail, value)).ToList();

        tokens.ShouldBe(["MAIL-9999", "MAIL-0001", "MAIL-0002"]);
        map.HighestCount.ShouldBe(3);
        map.TryRestore("MAIL-0001", out var value).ShouldBeTrue();
        value.ShouldBe("b");
    }

    [Test]
    public void The_numbers_run_out_after_as_many_as_there_are_from_any_start()
    {
        var map = new PseudonymMap(5000);
        for (var index = 0; index < PseudonymDefaults.MaxOrdinal; index++)
        {
            map.TokenFor(PseudonymKind.Mail, $"v{index}");
        }

        Should.Throw<PseudonymOrdinalLimitException>(() => map.TokenFor(PseudonymKind.Mail, "one more"));
    }

    [Test]
    public void The_maps_of_mcp_do_not_all_begin_at_one()
    {
        var store = new McpPseudonymMapStore(new AdjustableTimeProvider(Start));

        var firstTokens = Enumerable.Range(0, 8)
            .Select(_ => store.MapFor(Guid.NewGuid()).TokenFor(PseudonymKind.Name, "Vera Testname"))
            .ToList();

        firstTokens.Distinct().Count().ShouldBeGreaterThan(1);
    }
}
