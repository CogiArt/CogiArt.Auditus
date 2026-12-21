// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Services;
using Shouldly;

namespace CogiArt.Auditus.Tests.Domain;

/// <summary>
/// The extension version rule: only three whole numbers without a leading zero, each at most 65535, count as a version; the versions
/// compare as numbers part by part (0.10.0 is newer than 0.9.9); a missing or malformed version is too old; the stored length fits the
/// longest version.
/// </summary>
[TestFixture]
public sealed class VaultExtensionVersionRuleTests
{
    [TestCase("0.2.0", "0.2.0")]
    [TestCase("1.0.0", "1.0.0")]
    [TestCase("65535.65535.65535", "65535.65535.65535")]
    [TestCase(null, null)]
    [TestCase("", null)]
    [TestCase(" 0.2.0", null)]
    [TestCase("0.2.0 ", null)]
    [TestCase("0.2", null)]
    [TestCase("0.2.0.0", null)]
    [TestCase("00.2.0", null)]
    [TestCase("0.02.0", null)]
    [TestCase("-1.2.0", null)]
    [TestCase("+1.2.0", null)]
    [TestCase("0.2.0-beta", null)]
    [TestCase("v0.2.0", null)]
    [TestCase("65536.0.0", null)]
    [TestCase("99999.0.0", null)]
    [TestCase("٠.٢.٠", null)]
    [TestCase("0.2.0\n", null)]
    public void Only_three_plain_numbers_are_a_version(string? value, string? read) =>
        VaultExtensionVersionRule.Read(value).ShouldBe(read);

    [TestCase(VaultExtensionVersions.MinimumSupported, VaultExtensionVersionCheck.Supported)]
    [TestCase("0.2.1", VaultExtensionVersionCheck.Supported)]
    [TestCase("0.2.2", VaultExtensionVersionCheck.Supported)]
    [TestCase("0.2.0", VaultExtensionVersionCheck.ExtensionTooOld)]
    [TestCase("0.10.0", VaultExtensionVersionCheck.Supported)]
    [TestCase("0.2.10", VaultExtensionVersionCheck.Supported)]
    [TestCase("0.99.99", VaultExtensionVersionCheck.Supported)]
    [TestCase("1.0.0", VaultExtensionVersionCheck.Supported)]
    [TestCase("0.1.9", VaultExtensionVersionCheck.ExtensionTooOld)]
    [TestCase("0.1.99", VaultExtensionVersionCheck.ExtensionTooOld)]
    [TestCase("0.0.0", VaultExtensionVersionCheck.ExtensionTooOld)]
    [TestCase("garbage", VaultExtensionVersionCheck.ExtensionTooOld)]
    [TestCase(null, VaultExtensionVersionCheck.ExtensionTooOld)]
    public void A_version_below_the_minimum_or_none_is_too_old(string? version, VaultExtensionVersionCheck check) =>
        VaultExtensionVersionRule.Check(version).ShouldBe(check);

    [Test]
    public void The_minimum_is_a_well_formed_version_and_the_longest_version_fits_the_stored_length()
    {
        VaultExtensionVersionRule.Read(VaultExtensionVersions.MinimumSupported).ShouldBe(VaultExtensionVersions.MinimumSupported);
        "65535.65535.65535".Length.ShouldBe(VaultExtensionVersions.MaxLength);
    }
}
