// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Models;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// The effective polling schedule: the owner's switch and interval over the configuration, the limits, and the operator kill switch.
/// </summary>
[TestFixture]
public class PollingScheduleProviderTests
{
    private const int DefaultIntervalMinutes = 15;
    private const int ConfiguredIntervalMinutes = 7;
    private const int StoredIntervalMinutes = 30;

    private IAuditusSettingsRepository _repository = null!;

    [SetUp]
    public void SetUp() => _repository = Substitute.For<IAuditusSettingsRepository>();

    [Test]
    public void The_configured_default_interval_is_fifteen_minutes()
    {
        new AuditusOptions().PollIntervalMinutes.ShouldBe(DefaultIntervalMinutes);
        new AuditusOptions().PollingEnabled.ShouldBeTrue();
    }

    [Test]
    public async Task Without_a_stored_row_the_reading_is_on_with_the_default_interval()
    {
        _repository.FindAsync(Arg.Any<CancellationToken>()).Returns((AuditusSetting?)null);

        var schedule = await NewProvider(new AuditusOptions()).GetAsync(CancellationToken.None);

        schedule.ShouldBe(new EffectivePollingSchedule(true, DefaultIntervalMinutes, false));
        schedule.Enabled.ShouldBeTrue();
    }

    [Test]
    public async Task A_stored_row_without_an_interval_uses_the_configured_one_and_is_on_by_default()
    {
        _repository.FindAsync(Arg.Any<CancellationToken>()).Returns(new AuditusSetting { NoteLanguage = "de" });

        var schedule = await NewProvider(new AuditusOptions { PollIntervalMinutes = ConfiguredIntervalMinutes }).GetAsync(CancellationToken.None);

        schedule.ShouldBe(new EffectivePollingSchedule(true, ConfiguredIntervalMinutes, false));
    }

    [Test]
    public async Task The_stored_interval_wins_over_the_configured_one()
    {
        _repository.FindAsync(Arg.Any<CancellationToken>()).Returns(new AuditusSetting { PollIntervalMinutes = StoredIntervalMinutes });

        var schedule = await NewProvider(new AuditusOptions { PollIntervalMinutes = ConfiguredIntervalMinutes }).GetAsync(CancellationToken.None);

        schedule.PollIntervalMinutes.ShouldBe(StoredIntervalMinutes);
    }

    [Test]
    public async Task The_owners_switch_off_turns_the_schedule_off_but_stays_visible_as_the_switch()
    {
        _repository.FindAsync(Arg.Any<CancellationToken>()).Returns(new AuditusSetting { AutoPollingEnabled = false });

        var schedule = await NewProvider(new AuditusOptions()).GetAsync(CancellationToken.None);

        schedule.AutoPollingEnabled.ShouldBeFalse();
        schedule.DisabledByServer.ShouldBeFalse();
        schedule.Enabled.ShouldBeFalse();
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task The_kill_switch_of_the_configuration_wins_over_whatever_the_owner_chose(bool ownersSwitch)
    {
        _repository.FindAsync(Arg.Any<CancellationToken>()).Returns(new AuditusSetting { AutoPollingEnabled = ownersSwitch });

        var schedule = await NewProvider(new AuditusOptions { PollingEnabled = false }).GetAsync(CancellationToken.None);

        schedule.AutoPollingEnabled.ShouldBe(ownersSwitch);
        schedule.DisabledByServer.ShouldBeTrue();
        schedule.Enabled.ShouldBeFalse();
    }

    [TestCase(0, AuditusSettingLimits.MinPollIntervalMinutes)]
    [TestCase(-5, AuditusSettingLimits.MinPollIntervalMinutes)]
    [TestCase(1, AuditusSettingLimits.MinPollIntervalMinutes)]
    [TestCase(4, AuditusSettingLimits.MinPollIntervalMinutes)]
    [TestCase(AuditusSettingLimits.MinPollIntervalMinutes, AuditusSettingLimits.MinPollIntervalMinutes)]
    [TestCase(AuditusSettingLimits.MaxPollIntervalMinutes + 1, AuditusSettingLimits.MaxPollIntervalMinutes)]
    public async Task A_configured_interval_outside_the_range_is_pulled_into_it(int configured, int expected)
    {
        _repository.FindAsync(Arg.Any<CancellationToken>()).Returns((AuditusSetting?)null);

        var schedule = await NewProvider(new AuditusOptions { PollIntervalMinutes = configured }).GetAsync(CancellationToken.None);

        schedule.PollIntervalMinutes.ShouldBe(expected);
    }

    [Test]
    public void The_limits_of_the_owners_interval_are_five_minutes_to_a_day()
    {
        AuditusSettingLimits.MinPollIntervalMinutes.ShouldBe(5);
        AuditusSettingLimits.MaxPollIntervalMinutes.ShouldBe(1440);
    }

    private PollingScheduleProvider NewProvider(AuditusOptions options) => new(_repository, Options.Create(options));
}
