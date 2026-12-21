// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// Placing a new or changed sender block rule: a twin is AlreadyExists, a rule a broader one covers is refused with that rule, a rule
/// that covers narrower ones names them for the merge, and a changed rule is never compared with itself.
/// </summary>
[TestFixture]
public class SenderBlockRulePlannerTests
{
    private static readonly SenderBlockRule Address = Rule(SenderBlockScope.Address, "jobs@example.org", null);
    private static readonly SenderBlockRule AddressWithPhrase = Rule(SenderBlockScope.Address, "jobs@example.org", "Ist unnötig");
    private static readonly SenderBlockRule OtherAddress = Rule(SenderBlockScope.Address, "news@example.org", "News");

    [Test]
    public void A_twin_is_already_there()
    {
        SenderBlockRulePlanner.Plan([Address], SenderBlockScope.Address, "JOBS@example.org", null).Outcome
            .ShouldBe(SenderBlockWriteOutcome.AlreadyExists);
    }

    [Test]
    public void A_covered_rule_is_refused_with_the_covering_rule()
    {
        var plan = SenderBlockRulePlanner.Plan([Address], SenderBlockScope.Address, "jobs@example.org", "Ist unnötig");

        plan.Outcome.ShouldBe(SenderBlockWriteOutcome.CoveredByRule);
        plan.CoveringRule.ShouldBe(Address);
    }

    [Test]
    public void A_broader_rule_names_the_narrower_rules_it_covers()
    {
        var plan = SenderBlockRulePlanner.Plan([AddressWithPhrase, OtherAddress], SenderBlockScope.Domain, "example.org", null);

        plan.Outcome.ShouldBe(SenderBlockWriteOutcome.Saved);
        plan.Covered.ShouldBe([AddressWithPhrase, OtherAddress], ignoreOrder: true);
    }

    [Test]
    public void A_changed_rule_is_not_compared_with_itself()
    {
        var plan = SenderBlockRulePlanner.Plan([AddressWithPhrase, Address], SenderBlockScope.Address, "jobs@example.org", null, Address.Id);

        plan.Outcome.ShouldBe(SenderBlockWriteOutcome.Saved);
        plan.Covered.ShouldBe([AddressWithPhrase]);
    }

    private static SenderBlockRule Rule(SenderBlockScope scope, string sender, string? phrase) =>
        new() { Id = Guid.NewGuid(), Channel = SenderBlockChannel.Mail, Scope = scope, Sender = sender, SubjectPhrase = phrase };
}
