// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Assistant.Resources;
using CogiArt.Auditus.Api.Application.Assistant.Skills;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Domain.Enums;
using NSubstitute;
using Shouldly;
using static CogiArt.Auditus.Tests.Application.AssistantSkillTestSupport;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// The get_token_budget skill reports today's tokens, the daily budget, what is left, whether the budget is used up and today's web
/// searches, from read-only interfaces; the budget is shared with the mail processing.
/// </summary>
[TestFixture]
public class GetTokenBudgetSkillTests
{
    private static readonly DateOnly Today = new(2026, 12, 1);

    private ILlmUsageReader _usage = null!;
    private IAuditusSettingsProvider _settings = null!;
    private IAuditusClock _clock = null!;

    [SetUp]
    public void SetUp()
    {
        _usage = Substitute.For<ILlmUsageReader>();
        _settings = Substitute.For<IAuditusSettingsProvider>();
        _clock = Substitute.For<IAuditusClock>();
        _clock.Today.Returns(Today);
    }

    [TestCase(1_200, 5_000, 3_800, false)]
    [TestCase(5_000, 5_000, 0, true)]
    [TestCase(6_000, 5_000, 0, true)]
    [TestCase(0, 0, 0, true)]
    public async Task The_numbers_of_today_are_reported(int used, int budget, int left, bool usedUp)
    {
        _usage.GetTotalTokensAsync(Today, Arg.Any<CancellationToken>()).Returns(used);
        _usage.GetWebSearchCountAsync(Today, Arg.Any<CancellationToken>()).Returns(3);
        _settings.GetAsync(Arg.Any<CancellationToken>()).Returns(new EffectiveAuditusSettings("de", budget, StartGreetingMode.Model));

        var result = await new GetTokenBudgetSkill(_usage, _settings, _clock).ExecuteAsync(Call(), CancellationToken.None);

        result.Success.ShouldBeTrue();
        result.ContainsExternalContent.ShouldBeFalse();
        result.Data.ShouldBe(new AssistantTokenBudgetResult(Today, used, budget, left, usedUp, 3));
    }

    [Test]
    public void It_is_read_only_and_takes_no_parameter()
    {
        var skill = new GetTokenBudgetSkill(_usage, _settings, _clock);

        skill.IsReadOnly.ShouldBeTrue();
        skill.Name.ShouldBe("get_token_budget");
        skill.Parameters.ShouldBeEmpty();
    }
}
