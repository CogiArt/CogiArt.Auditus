// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Services;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

[TestFixture]
public class ProductVersionTests
{
    private const string DevelopmentDefault = "0.0.0-dev";

    [TestCase("1.2.3", "1.2.3")]
    [TestCase("1.2.3+b5ec655f0123456789", "1.2.3")]
    [TestCase("1.0.0-rc.1+abc", "1.0.0-rc.1")]
    [TestCase(" 2.0.1 ", "2.0.1")]
    public void The_product_version_is_the_informational_version_without_build_metadata(string informational, string expected)
    {
        ProductVersion.Of(informational).ShouldBe(expected);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("+abc")]
    public void A_missing_version_reads_as_zero(string? informational)
    {
        ProductVersion.Of(informational).ShouldBe(ProductVersion.Unknown);
    }

    [Test]
    public void An_unstamped_build_carries_the_development_default_and_never_the_first_release_number()
    {
        ProductVersion.Current.ShouldBe(DevelopmentDefault);
    }
}
