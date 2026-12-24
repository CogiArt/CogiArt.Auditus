// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.LinkedDevices;
using CogiArt.Auditus.Tests.LinkedDevices;
using Shouldly;

namespace CogiArt.Auditus.Tests.Infrastructure;

/// <summary>
/// A request whose write fails although the helper got the line, answered and exited: the answer that arrived counts, whether the
/// session has read it already or it is still in the pipe. Without an answer the request gives null.
/// </summary>
[TestFixture]
public class HelperSessionFailedWriteTests
{
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan InFlight = TimeSpan.FromMilliseconds(300);

    private FakeHelper _fake = null!;
    private HelperGatedProcess _process = null!;
    private HelperSession _session = null!;
    private ManualTimeProvider _clock = null!;

    [SetUp]
    public async Task SetUp()
    {
        _fake = new FakeHelper();
        _process = new HelperGatedProcess(_fake.Process);
        _clock = new ManualTimeProvider(new DateTimeOffset(2026, 11, 28, 8, 0, 0, TimeSpan.Zero));
        _session = new HelperSession(
            _process,
            new HelperSessionStart(
                Guid.NewGuid(), HelperNetwork.WhatsApp, "/data/store.db", LinkedDeviceTestData.TestKey, LinkedDeviceTestData.TestKey, true),
            new RecordingIntakeHandler(), new RecordingSessionObserver(),
            _clock,
            new CapturingLogger<HelperSession>(new LogCapture()));
        (await _session.OpenAsync(CancellationToken.None)).ShouldBeNull();
    }

    [TearDown]
    public async Task TearDown()
    {
        await _session.DisposeAsync();
        await _process.DisposeAsync();
    }

    [Test]
    public async Task An_unlink_answer_read_before_the_write_failed_counts()
    {
        _process.Stdin.BeforeFlush = () => _session.Completion.WaitAsync(WaitLimit);

        var unlinked = await _session.UnlinkAsync(CancellationToken.None).WaitAsync(WaitLimit);

        unlinked.ShouldBe(true);
    }

    [Test]
    public async Task An_unlink_answer_still_in_the_pipe_when_the_write_fails_counts()
    {
        var delivered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _process.Stdout.Gate = delivered.Task;
        _process.Stdin.BeforeFlush = () => _fake.Process.WaitForExitAsync(CancellationToken.None).WaitAsync(WaitLimit);
        _process.Stdin.AfterFailedFlush = () => _ = Task.Delay(InFlight).ContinueWith(_ => delivered.TrySetResult(), TaskScheduler.Default);

        var unlinked = await _session.UnlinkAsync(CancellationToken.None).WaitAsync(WaitLimit);

        unlinked.ShouldBe(true);
    }

    [Test]
    public async Task An_unlink_whose_helper_exited_without_an_answer_gives_null_when_the_write_fails()
    {
        _fake.Respond = _ => [];
        _process.Stdin.BeforeFlush = () => _fake.Process.WaitForExitAsync(CancellationToken.None).WaitAsync(WaitLimit);

        var unlinked = await _session.UnlinkAsync(CancellationToken.None).WaitAsync(WaitLimit);

        unlinked.ShouldBeNull();
    }

    [Test]
    public async Task The_wait_for_the_rest_of_stdout_of_an_exited_helper_is_bounded()
    {
        _process.Stdout.Gate = new TaskCompletionSource().Task;
        _process.Stdin.BeforeFlush = () => _fake.Process.WaitForExitAsync(CancellationToken.None).WaitAsync(WaitLimit);

        var unlinking = _session.UnlinkAsync(CancellationToken.None);
        var elapsed = await FakeTimeSteps.AdvanceUntilDoneAsync(_clock, unlinking, TimeSpan.FromSeconds(1), 30);

        (await unlinking).ShouldBeNull();
        elapsed.ShouldBe(TimeSpan.FromSeconds(LinkedDeviceDefaults.TerminateGraceSeconds));
        _session.Completion.IsCompleted.ShouldBeTrue();
    }
}
