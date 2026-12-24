// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Assistant.Resources;
using CogiArt.Auditus.Api.Application.Assistant.Skills;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Queries;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Mediator;
using NSubstitute;
using Shouldly;
using static CogiArt.Auditus.Tests.Application.AssistantSkillTestSupport;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// The get_pipeline_status skill reports whether a pass runs, the polling switch, how the last pass ended and the note counts of the
/// assistant's own repository (which leave out notes excluded from AI). The counters of a pass are not reported: they include
/// messages that never reach a model.
/// </summary>
[TestFixture]
public class GetPipelineStatusSkillTests
{
    private static readonly DateTime Started = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);

    private IRequestHandler<GetPipelineStatusQuery, PipelineStatus> _status = null!;
    private IAssistantReadRepository _repository = null!;

    [SetUp]
    public void SetUp()
    {
        _status = Substitute.For<IRequestHandler<GetPipelineStatusQuery, PipelineStatus>>();
        _repository = Substitute.For<IAssistantReadRepository>();
        _repository.CountNotesByStateAsync(Arg.Any<CancellationToken>()).Returns(new AssistantNoteCounts(4, 2, 9));
    }

    [Test]
    public async Task The_status_and_the_counts_of_the_repository_are_reported_without_the_pass_counters()
    {
        var counters = new PipelineRunResult(11, 7, 3, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, Notified: 5);
        _status.Handle(Arg.Any<GetPipelineStatusQuery>(), Arg.Any<CancellationToken>()).Returns(new PipelineStatus(
            true, Started, new PipelineLastPass(Started.AddMinutes(-10), Started.AddMinutes(-9), PipelinePassOutcome.Completed, counters), true, 15, false));

        var result = await new GetPipelineStatusSkill(_status, _repository).ExecuteAsync(Call(), CancellationToken.None);

        result.Success.ShouldBeTrue();
        result.ContainsExternalContent.ShouldBeFalse();
        var data = result.Data.ShouldBeOfType<AssistantPipelineStatusResult>();
        data.Running.ShouldBeTrue();
        data.PollingEnabled.ShouldBeTrue();
        data.PollIntervalMinutes.ShouldBe(15);
        data.LastPass.ShouldNotBeNull().Outcome.ShouldBe(PipelinePassOutcome.Completed);
        data.NoteCounts.ShouldBe(new AssistantNoteCounts(4, 2, 9));
        MemberNames(result).ShouldNotContain("Counters");
        MemberNames(result).ShouldNotContain("Fetched");
        MemberNames(result).ShouldNotContain("Notified");
    }

    [Test]
    public async Task Without_a_finished_pass_the_last_pass_is_absent()
    {
        _status.Handle(Arg.Any<GetPipelineStatusQuery>(), Arg.Any<CancellationToken>())
            .Returns(new PipelineStatus(false, null, null, false, 5, false));

        var result = await new GetPipelineStatusSkill(_status, _repository).ExecuteAsync(Call(), CancellationToken.None);

        result.Data.ShouldBeOfType<AssistantPipelineStatusResult>().LastPass.ShouldBeNull();
    }

    [Test]
    public void It_is_read_only_and_takes_no_parameter()
    {
        var skill = new GetPipelineStatusSkill(_status, _repository);

        skill.IsReadOnly.ShouldBeTrue();
        skill.Name.ShouldBe("get_pipeline_status");
        skill.Parameters.ShouldBeEmpty();
    }
}
