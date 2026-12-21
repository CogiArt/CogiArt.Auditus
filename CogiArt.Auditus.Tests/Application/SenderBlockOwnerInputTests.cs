// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// A sender the owner types in: an address or a domain stored as typed in lower case (with the whole domain an address gives its
/// domain), anything that is no plausible address or host name refused, and a stored typed-in rule holds back a mail of that sender.
/// </summary>
[TestFixture]
public class SenderBlockOwnerInputTests
{
    [TestCase(" Jobs-Listings@LinkedIn.com ", false, "jobs-listings@linkedin.com")]
    [TestCase("first.last+tag@mail.example.org", false, "first.last+tag@mail.example.org")]
    [TestCase("Example.ORG", true, "example.org")]
    [TestCase("x@Shop.Example.org", true, "shop.example.org")]
    [TestCase("info@bücher.de", false, "info@bücher.de")]
    public void A_plausible_sender_is_stored_in_lower_case(string raw, bool wholeDomain, string expected) =>
        SenderBlockInputRule.SenderOfOwnerInput(raw, wholeDomain).ShouldBe(expected);

    [TestCase(null, false)]
    [TestCase("   ", false)]
    [TestCase("example.org", false)]
    [TestCase("nodot", true)]
    [TestCase("a@localhost", false)]
    [TestCase("a@b@example.org", false)]
    [TestCase("a@b@example.org", true)]
    [TestCase("a b@example.org", false)]
    [TestCase(".a@example.org", false)]
    [TestCase("a.@example.org", false)]
    [TestCase("a..b@example.org", false)]
    [TestCase("a(b)@example.org", false)]
    [TestCase("a@example.org.", false)]
    [TestCase("a@.example.org", false)]
    [TestCase("a@example..org", false)]
    [TestCase("a@-example.org", false)]
    [TestCase("a@exa_mple.org", false)]
    [TestCase("a@[127.0.0.1]", false)]
    [TestCase("a​@example.org", false)]
    [TestCase("a@example.org\u0000", false)]
    [TestCase("paypal.com\u3002", true)]
    [TestCase("a@paypal.com\uff0e", false)]
    public void A_sender_that_is_no_plausible_address_or_domain_is_refused(string? raw, bool wholeDomain) =>
        SenderBlockInputRule.SenderOfOwnerInput(raw, wholeDomain).ShouldBeNull();

    [Test]
    public void A_too_long_local_part_or_sender_is_refused()
    {
        SenderBlockInputRule.SenderOfOwnerInput($"{new string('a', 65)}@example.org", false).ShouldBeNull();
        SenderBlockInputRule.SenderOfOwnerInput($"{new string('a', 64)}@example.org", false).ShouldNotBeNull();
        SenderBlockInputRule.SenderOfOwnerInput($"{string.Join('.', Enumerable.Repeat(new string('a', 60), 5))}.org", true).ShouldBeNull();
    }

    [Test]
    public void A_typed_in_rule_holds_back_a_mail_of_that_sender_as_it_was_captured()
    {
        var address = SenderBlockInputRule.SenderOfOwnerInput("Jobs@Shop.Example.org", false)!;
        var domain = SenderBlockInputRule.SenderOfOwnerInput("shop.example.org", true)!;
        var rules = new List<SenderBlockRule>
        {
            new() { Id = Guid.NewGuid(), Channel = SenderBlockChannel.Mail, Scope = SenderBlockScope.Address, Sender = address },
        };

        SenderBlockMatcher.FirstMatch(rules, SenderBlockChannel.Mail, "jobs@shop.example.org", "Hi", ServiceAuthenticity.None).ShouldNotBeNull();
        rules[0] = new SenderBlockRule { Id = Guid.NewGuid(), Channel = SenderBlockChannel.Mail, Scope = SenderBlockScope.Domain, Sender = domain };
        SenderBlockMatcher.FirstMatch(rules, SenderBlockChannel.Mail, "Other@Shop.Example.org", "Hi", ServiceAuthenticity.None).ShouldNotBeNull();
    }
}
