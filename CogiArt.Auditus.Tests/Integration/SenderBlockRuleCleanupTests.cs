// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// The cleanup at the start: stored rules a broader rule covers are merged into it with their hits, of two twins the older stays, a
/// chain ends at the broadest rule, unrelated rules stay, and a second run changes nothing.
/// </summary>
[TestFixture]
public class SenderBlockRuleCleanupTests
{
    private static readonly DateTime Old = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task Covered_rules_are_merged_into_the_broadest_rule_and_a_second_run_changes_nothing()
    {
        var domain = await AddAsync(SenderBlockScope.Domain, "example.org", null, 1, Old.AddHours(2), Old.AddDays(3));
        await AddAsync(SenderBlockScope.Address, "jobs@example.org", null, 2, Old, Old);
        await AddAsync(SenderBlockScope.Address, "jobs@example.org", "Ist unnötig", 3, Old.AddHours(5), Old.AddDays(1));
        var twinOlder = await AddAsync(SenderBlockScope.Address, "a@other.org", "news", 4, null, Old);
        await AddAsync(SenderBlockScope.Address, "A@other.org", "NEWS", 5, null, Old.AddDays(1));
        var unrelated = await AddAsync(SenderBlockScope.Address, "b@other.org", "news", 6, null, Old);

        await RunAsync();
        await RunAsync();

        var rules = await ListAsync();
        rules.Select(rule => rule.Id).ShouldBe([domain, twinOlder, unrelated], ignoreOrder: true);
        var kept = rules.Single(rule => rule.Id == domain);
        kept.HitCount.ShouldBe(6);
        kept.LastHitUtc.ShouldBe(Old.AddHours(5));
        rules.Single(rule => rule.Id == twinOlder).HitCount.ShouldBe(9);
        rules.Single(rule => rule.Id == unrelated).HitCount.ShouldBe(6);
    }

    private static async Task RunAsync()
    {
        await using var context = TestDatabase.CreateContext();
        await new SenderBlockRuleCleanup(new SenderBlockRuleRepository(context), NullLogger<SenderBlockRuleCleanup>.Instance)
            .RunAsync(CancellationToken.None);
    }

    private static async Task<List<SenderBlockRule>> ListAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.SenderBlockRules.AsNoTracking().ToListAsync();
    }

    private static async Task<Guid> AddAsync(
        SenderBlockScope scope, string sender, string? phrase, int hits, DateTime? lastHitUtc, DateTime createdUtc)
    {
        var rule = new SenderBlockRule
        {
            Id = Guid.NewGuid(), Channel = SenderBlockChannel.Mail, Scope = scope, Sender = sender, SubjectPhrase = phrase, HitCount = hits,
            LastHitUtc = lastHitUtc, CreatedUtc = createdUtc,
        };
        await using var context = TestDatabase.CreateContext();
        context.SenderBlockRules.Add(rule);
        await context.SaveChangesAsync();
        return rule.Id;
    }
}
