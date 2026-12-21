// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Services;
using Shouldly;

namespace CogiArt.Auditus.Tests.Domain;

/// <summary>
/// The fixed rules of the channel vault: the service keys an entry may carry, the one shape of an extension origin and the allowed range
/// of the key derivation.
/// </summary>
[TestFixture]
public sealed class VaultRulesTests
{
    private const string ValidOrigin = "chrome-extension://abcdefghijklmnopabcdefghijklmnop";
    private const string FirefoxOrigin = "moz-extension://3f2a1b4c-5d6e-4f70-8a9b-0c1d2e3f4a5b";
    private static readonly byte[] Salt16 = new byte[VaultDefaults.SaltBytes];

    [Test]
    public void The_service_keys_are_the_known_services_and_the_five_password_chat_kinds()
    {
        VaultServiceKeys.All.Count.ShouldBe(KnownServices.All.Count + 5);
        VaultServiceKeys.All.ShouldContain("instagram");
        VaultServiceKeys.All.ShouldContain("github");
        VaultServiceKeys.All.ShouldContain("slack");
        VaultServiceKeys.All.ShouldContain("hackernews");
        VaultServiceKeys.All.ShouldNotContain("telegram");
        VaultServiceKeys.All.ShouldNotContain("whatsapp");
        VaultServiceKeys.All.ShouldNotContain("signal");
        VaultServiceKeys.All.ShouldNotContain("imap");
        VaultServiceKeys.All.Distinct().Count().ShouldBe(VaultServiceKeys.All.Count);
        VaultServiceKeys.All.ShouldAllBe(key => key.Length <= VaultDefaults.ServiceKeyLength && key.All(char.IsAsciiLetterLower));
    }

    [Test]
    public void The_service_keys_are_exactly_the_eighteen_the_extension_knows_in_the_same_order()
    {
        VaultServiceKeys.All.ShouldBe(
        [
            "github", "facebook", "instagram", "linkedin", "reddit", "discord", "tiktok", "snapchat", "quora", "pinterest", "tumblr",
            "teams", "meta", "slack", "mastodon", "misskey", "hackernews", "discourse",
        ]);
    }

    [TestCase("instagram", true)]
    [TestCase("Instagram", false)]
    [TestCase("telegram", false)]
    [TestCase("", false)]
    [TestCase(null, false)]
    public void Only_a_listed_key_is_known(string? key, bool known) => VaultServiceKeys.IsKnown(key).ShouldBe(known);

    [TestCase(ValidOrigin, true)]
    [TestCase("chrome-extension://abcdefghijklmnopabcdefghijklmno", false)]
    [TestCase("chrome-extension://abcdefghijklmnopabcdefghijklmnopa", false)]
    [TestCase("chrome-extension://ABCDEFGHIJKLMNOPABCDEFGHIJKLMNOP", false)]
    [TestCase("chrome-extension://qbcdefghijklmnopabcdefghijklmnop", false)]
    [TestCase("chrome-extension://abcdefghijklmnopabcdefghijklmnop/", false)]
    [TestCase("moz-extension://abcdefghijklmnopabcdefghijklmnop", false)]
    [TestCase(FirefoxOrigin, true)]
    [TestCase("moz-extension://3F2A1B4C-5D6E-4F70-8A9B-0C1D2E3F4A5B", false)]
    [TestCase("moz-extension://{3f2a1b4c-5d6e-4f70-8a9b-0c1d2e3f4a5b}", false)]
    [TestCase("moz-extension://3f2a1b4c5d6e4f708a9b0c1d2e3f4a5b", false)]
    [TestCase("moz-extension://3f2a1b4c-5d6e-4f70-8a9b-0c1d2e3f4a5", false)]
    [TestCase("moz-extension://3f2a1b4c-5d6e-4f70-8a9b-0c1d2e3f4a5b/", false)]
    [TestCase("moz-extension://3f2a1b4c-5d6e-4f70-8a9b-0c1d2e3f4a5g", false)]
    [TestCase("moz-extension://auditus-channel-vault@klacks", false)]
    [TestCase("chrome-extension://3f2a1b4c-5d6e-4f70-8a9b-0c1d2e3f4a5b", false)]
    [TestCase("safari-web-extension://3f2a1b4c-5d6e-4f70-8a9b-0c1d2e3f4a5b", false)]
    [TestCase("https://evil.example", false)]
    [TestCase("null", false)]
    [TestCase(null, false)]
    public void Only_a_chrome_or_firefox_extension_origin_is_accepted(string? origin, bool accepted) =>
        ExtensionOriginRule.IsExtensionOrigin(origin).ShouldBe(accepted);

    [Test]
    public void An_origin_with_a_trailing_line_break_is_refused()
    {
        ExtensionOriginRule.IsExtensionOrigin(ValidOrigin + "\n").ShouldBeFalse();
        ExtensionOriginRule.IsExtensionOrigin(FirefoxOrigin + "\n").ShouldBeFalse();
    }

    [Test]
    public void Both_extension_origin_shapes_fit_the_stored_origin_length()
    {
        ValidOrigin.Length.ShouldBeLessThanOrEqualTo(VaultDefaults.ExtensionOriginLength);
        FirefoxOrigin.Length.ShouldBe(VaultDefaults.ExtensionOriginLength);
    }

    [TestCase(VaultDefaults.MinKdfIterations, true)]
    [TestCase(VaultDefaults.MinKdfIterations - 1, false)]
    [TestCase(VaultDefaults.MaxKdfIterations, true)]
    [TestCase(VaultDefaults.MaxKdfIterations + 1, false)]
    public void The_iterations_must_lie_in_the_allowed_range(int iterations, bool allowed) =>
        VaultKdfRule.IsAllowed(VaultDefaults.KdfAlgorithm, iterations, Salt16).ShouldBe(allowed);

    [Test]
    public void Another_algorithm_or_a_salt_of_another_length_is_refused()
    {
        VaultKdfRule.IsAllowed("PBKDF2-SHA512", VaultDefaults.MinKdfIterations, Salt16).ShouldBeFalse();
        VaultKdfRule.IsAllowed(VaultDefaults.KdfAlgorithm, VaultDefaults.MinKdfIterations, new byte[VaultDefaults.SaltBytes - 1]).ShouldBeFalse();
        VaultKdfRule.IsAllowed(VaultDefaults.KdfAlgorithm, VaultDefaults.MinKdfIterations, new byte[VaultDefaults.SaltBytes + 1]).ShouldBeFalse();
        VaultKdfRule.IsAllowed(VaultDefaults.KdfAlgorithm, VaultDefaults.MinKdfIterations, null).ShouldBeFalse();
    }
}
