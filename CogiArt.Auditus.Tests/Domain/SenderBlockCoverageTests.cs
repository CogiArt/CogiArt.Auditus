// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;
using Shouldly;

namespace CogiArt.Auditus.Tests.Domain;

/// <summary>
/// When one sender block rule covers another, with the filter's own semantics: the same address, or a domain that is the address's
/// domain (no sub-domains), letter case ignored; no phrase covers every phrase, a phrase covers a narrower phrase that contains it.
/// </summary>
[TestFixture]
public class SenderBlockCoverageTests
{
    [TestCase(SenderBlockScope.Address, "jobs@linkedin.com", null, SenderBlockScope.Address, "Jobs@LinkedIn.com", "Ist unnötig", true)]
    [TestCase(SenderBlockScope.Address, "jobs@linkedin.com", null, SenderBlockScope.Address, "jobs@linkedin.com", null, true)]
    [TestCase(SenderBlockScope.Address, "jobs@linkedin.com", "Ist", SenderBlockScope.Address, "jobs@linkedin.com", null, false)]
    [TestCase(SenderBlockScope.Address, "jobs@linkedin.com", null, SenderBlockScope.Address, "news@linkedin.com", null, false)]
    [TestCase(SenderBlockScope.Domain, "example.org", null, SenderBlockScope.Address, "a@Example.org", "x", true)]
    [TestCase(SenderBlockScope.Domain, "example.org", null, SenderBlockScope.Domain, "example.org", "x", true)]
    [TestCase(SenderBlockScope.Domain, "example.org", null, SenderBlockScope.Address, "a@sub.example.org", null, false)]
    [TestCase(SenderBlockScope.Domain, "example.org", "Rabatt", SenderBlockScope.Address, "a@example.org", "RABATT heute", true)]
    [TestCase(SenderBlockScope.Domain, "example.org", "Rabatt", SenderBlockScope.Address, "a@example.org", "News", false)]
    [TestCase(SenderBlockScope.Domain, "example.org", "Rabatt", SenderBlockScope.Address, "a@example.org", null, false)]
    [TestCase(SenderBlockScope.Address, "a@example.org", null, SenderBlockScope.Domain, "example.org", null, false)]
    public void A_rule_covers_another_only_when_it_holds_back_every_mail_the_other_would(
        SenderBlockScope broaderScope, string broaderSender, string? broaderPhrase,
        SenderBlockScope scope, string sender, string? phrase, bool expected) =>
        SenderBlockCoverage.Covers(Rule(broaderScope, broaderSender, broaderPhrase), SenderBlockChannel.Mail, scope, sender, phrase)
            .ShouldBe(expected);

    private static SenderBlockRule Rule(SenderBlockScope scope, string sender, string? phrase) =>
        new() { Id = Guid.NewGuid(), Channel = SenderBlockChannel.Mail, Scope = scope, Sender = sender, SubjectPhrase = phrase };
}
