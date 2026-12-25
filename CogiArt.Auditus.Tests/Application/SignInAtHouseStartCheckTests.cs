// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Tests.Api;
using CogiArt.Auditus.Tests.Infrastructure;
using NSubstitute;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// Every pair of marker file and stored state at the start: whether the application starts, whether the sign-in is handed over now, and
/// whether the log says so. The step itself is tested on the real database.
/// </summary>
[TestFixture]
public class SignInAtHouseStartCheckTests
{
    private const string NoNumber = "no number";

    private static readonly Guid Number = Guid.Parse("0b6f4c1e-5d2a-4f37-9a8b-c3d4e5f60718");
    private static readonly Guid Other = Guid.Parse("1c7a5d2f-6e3b-4a48-8b9c-d4e5f6071829");
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 8, 0, 0, TimeSpan.Zero);

    private string _folder = null!;
    private string _marker = null!;
    private IOwnerMove _move = null!;
    private LogCapture _logs = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = Directory.CreateTempSubdirectory("auditus-marker-").FullName;
        _marker = Path.Combine(_folder, "sign-in-at-house");
        _move = Substitute.For<IOwnerMove>();
        _logs = new LogCapture();
        StateIs(OwnerMovePhase.None, null);
        CatchUpAnswers(OwnerMoveHandOver.Done);
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    [Test]
    public async Task Without_the_file_an_open_door_starts_in_silence()
    {
        await RunAsync();

        _logs.Messages.ShouldBeEmpty();
        await ShouldNotHandOverAsync();
    }

    [Test]
    public async Task Where_the_platform_has_no_file_nothing_is_asked()
    {
        await RunAsync(null);

        _move.ReceivedCalls().ShouldBeEmpty();
    }

    [Test]
    public async Task A_file_with_a_new_number_hands_over_from_an_open_door()
    {
        await WriteAsync(Number);

        await RunAsync();

        await ShouldHandOverAsync();
    }

    [Test]
    public async Task A_file_with_the_number_of_the_running_move_hands_over()
    {
        StateIs(OwnerMovePhase.Running, Number);
        await WriteAsync(Number);

        await RunAsync();

        await ShouldHandOverAsync();
    }

    [TestCase(OwnerMovePhase.None)]
    [TestCase(OwnerMovePhase.Running)]
    public async Task A_hand_over_that_does_not_succeed_stops_the_start(OwnerMovePhase phase)
    {
        StateIs(phase, phase == OwnerMovePhase.Running ? Number : null);
        CatchUpAnswers(OwnerMoveHandOver.NotThisMove);
        await WriteAsync(Number);

        (await Should.ThrowAsync<InvalidOperationException>(() => RunAsync())).Message.ShouldBe(SignInAtHouseStartCheck.NotHandedOverProblem);
    }

    [Test]
    public async Task Without_an_emergency_link_an_open_door_stops_the_start_and_names_the_way_back()
    {
        CatchUpAnswers(OwnerMoveHandOver.NoEmergencyLink);
        await WriteAsync(Number);

        var problem = (await Should.ThrowAsync<InvalidOperationException>(() => RunAsync())).Message;

        problem.ShouldContain(SignInAtHouseStartCheck.NoEmergencyLinkProblem);
        problem.ShouldContain("auditus-owner --move-back --confirm");
    }

    [Test]
    public async Task Without_an_emergency_link_a_running_move_starts_closed_and_names_the_way_back()
    {
        StateIs(OwnerMovePhase.Running, Number);
        CatchUpAnswers(OwnerMoveHandOver.NoEmergencyLink);
        await WriteAsync(Number);

        await RunAsync();

        _logs.Messages.ShouldHaveSingleItem().ShouldContain("auditus-owner --move-back --confirm");
    }

    [Test]
    public async Task A_used_number_with_an_open_door_is_only_reported()
    {
        _move.IsUsedAsync(Number, Arg.Any<CancellationToken>()).Returns(true);
        await WriteAsync(Number);

        await RunAsync();

        _logs.Messages.Count.ShouldBe(1);
        await ShouldNotHandOverAsync();
    }

    [Test]
    public async Task A_file_without_a_number_stops_the_start_with_an_open_door()
    {
        await File.WriteAllTextAsync(_marker, NoNumber);

        (await Should.ThrowAsync<InvalidOperationException>(() => RunAsync())).Message.ShouldBe(SignInAtHouseStartCheck.UnreadableProblem);
        await ShouldNotHandOverAsync();
    }

    [TestCase(OwnerMovePhase.Running)]
    [TestCase(OwnerMovePhase.Moved)]
    [TestCase(OwnerMovePhase.Unknown)]
    public async Task With_a_closed_door_a_missing_a_damaged_and_another_file_start_closed_with_a_report(OwnerMovePhase phase)
    {
        StateIs(phase, phase == OwnerMovePhase.Unknown ? null : Number);

        await RunAsync();
        await File.WriteAllTextAsync(_marker, NoNumber);
        await RunAsync();
        await WriteAsync(Other);
        await RunAsync();

        _logs.Messages.Count.ShouldBe(3);
        await ShouldNotHandOverAsync();
    }

    [Test]
    public async Task A_moved_sign_in_with_its_file_starts_in_silence()
    {
        StateIs(OwnerMovePhase.Moved, Number);
        await WriteAsync(Number);

        await RunAsync();

        _logs.Messages.ShouldBeEmpty();
        await ShouldNotHandOverAsync();
    }

    private void StateIs(OwnerMovePhase phase, Guid? number) =>
        _move.ReadStateAsync(Arg.Any<CancellationToken>()).Returns(new OwnerMoveState(phase, number));

    private void CatchUpAnswers(OwnerMoveHandOver outcome) =>
        _move.CatchUpAsync(Arg.Any<Guid>(), Arg.Any<SignInHandOverCheck>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(outcome);

    private Task ShouldHandOverAsync() =>
        _move.Received(1).CatchUpAsync(Number, Arg.Any<SignInHandOverCheck>(), Now.UtcDateTime, Arg.Any<CancellationToken>());

    private Task ShouldNotHandOverAsync() =>
        _move.DidNotReceive().CatchUpAsync(
            Arg.Any<Guid>(), Arg.Any<SignInHandOverCheck>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>());

    private Task WriteAsync(Guid number) => File.WriteAllTextAsync(_marker, $"{number}\n");

    private Task RunAsync() => RunAsync(_marker);

    private Task RunAsync(string? path) =>
        new SignInAtHouseStartCheck(
                _move, HandOverChecks.Of(), new AdjustableTimeProvider(Now), new CapturingLogger<SignInAtHouseStartCheck>(_logs), path)
            .RunAsync(CancellationToken.None);
}
