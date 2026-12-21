// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Services;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

[TestFixture]
public class TokenCountTests
{
    [Test]
    public void Negative_counts_count_as_zero_and_the_sum_is_capped_at_the_largest_int()
    {
        TokenCount.Sum(3, -7, 4).ShouldBe(7);
        TokenCount.Sum(-1).ShouldBe(0);
        TokenCount.Sum().ShouldBe(0);
        TokenCount.Sum(int.MaxValue, int.MaxValue, 1).ShouldBe(int.MaxValue);
        TokenCount.Sum(int.MinValue, int.MaxValue).ShouldBe(int.MaxValue);
    }
}
