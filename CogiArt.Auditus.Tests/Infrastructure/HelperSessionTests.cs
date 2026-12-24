// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.LinkedDevices;
using CogiArt.Auditus.Tests.LinkedDevices;
using Shouldly;

namespace CogiArt.Auditus.Tests.Infrastructure;

/// <summary>
/// One session against the in-process fake: hello and start, the timeouts of both, a hello of another network or major, the requests
/// (status, drain, unlink), and the orderly shutdown. Limits are measured with the fake clock.
/// </summary>
[TestFixture]
public class HelperSessionTests
{
    private ManualTimeProvider _clock = null!;
    private RecordingIntakeHandler _handler = null!;
    private RecordingSessionObserver _observer = null!;
    private LogCapture _logs = null!;

    [SetUp]
    public void SetUp()
    {
        _clock = new ManualTimeProvider(new DateTimeOffset(2026, 11, 28, 8, 0, 0, TimeSpan.Zero));
        _handler = new RecordingIntakeHandler();
        _observer = new RecordingSessionObserver();
        _logs = new LogCapture();
    }

    [Test]
    public async Task A_session_opens_with_hello_start_and_state_and_the_keys_travel_only_in_the_start_line()
    {
        var fake = new FakeHelper();
        await using var session = Session(fake, HelperNetwork.WhatsApp);

        (await session.OpenAsync(CancellationToken.None)).ShouldBeNull();

        session.Hello!.Network.ShouldBe(HelperNetwork.WhatsApp);
        session.LastState!.State.ShouldBe(HelperNetworkState.Idle);
        var start = JsonDocument.Parse(fake.Received.Single(line => FakeHelper.TypeOf(line) == "start")).RootElement;
        start.GetProperty("storeKey").GetString().ShouldBe(LinkedDeviceTestData.TestKeyBase64);
        start.GetProperty("deviceName").GetString().ShouldBe("CogiArt Auditus (read-only)");
        fake.Received.Where(line => FakeHelper.TypeOf(line) != "start")
            .ShouldAllBe(line => !line.Contains(LinkedDeviceTestData.TestKeyBase64, StringComparison.Ordinal));
    }

    [Test]
    public async Task A_helper_without_hello_is_killed_after_the_hello_timeout()
    {
        var fake = new FakeHelper(hello: null);
        await using var session = Session(fake, HelperNetwork.WhatsApp);

        var opening = session.OpenAsync(CancellationToken.None);
        var elapsed = await FakeTimeSteps.AdvanceUntilDoneAsync(_clock, opening, TimeSpan.FromSeconds(1), 30);

        (await opening)!.ShouldBe(new HelperSessionEnd(HelperSessionEndKind.TimedOut, HelperFaultCodes.HelloTimeout));
        elapsed.ShouldBeInRange(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(11));
        fake.Process.Disposed.ShouldBeTrue();
    }

    [Test]
    public async Task A_helper_that_ends_before_hello_is_an_exit_and_no_hello_timeout()
    {
        var fake = new FakeHelper(hello: null);
        await using var session = Session(fake, HelperNetwork.WhatsApp);

        var opening = session.OpenAsync(CancellationToken.None);
        fake.CloseStdout();

        (await opening.WaitAsync(TimeSpan.FromSeconds(10)))!.ShouldBe(new HelperSessionEnd(HelperSessionEndKind.Exited, null));
        fake.Process.Disposed.ShouldBeTrue();
    }

    [Test]
    public async Task A_helper_that_ends_before_it_answers_start_is_an_exit_and_no_start_timeout()
    {
        var fake = new FakeHelper { Respond = _ => [] };
        await using var session = Session(fake, HelperNetwork.WhatsApp);

        var context = new CollectingSynchronizationContext();
        var opening = context.Enter(() => session.OpenAsync(CancellationToken.None));
        await CollectingSynchronizationContext.WaitUntilAsync(() => fake.ReceivedTypes.Contains("start"), context.RunPending);
        fake.CloseStdout();
        await CollectingSynchronizationContext.WaitUntilAsync(() => opening.IsCompleted, context.RunPending);

        (await opening)!.ShouldBe(new HelperSessionEnd(HelperSessionEndKind.Exited, null));
        fake.Process.Disposed.ShouldBeTrue();
    }

    [Test]
    public async Task A_helper_that_never_answers_start_is_killed_and_counted_as_a_crash()
    {
        var fake = new FakeHelper { Respond = _ => [] };
        await using var session = Session(fake, HelperNetwork.WhatsApp);

        var opening = session.OpenAsync(CancellationToken.None);
        var elapsed = await FakeTimeSteps.AdvanceUntilDoneAsync(_clock, opening, TimeSpan.FromSeconds(1), 60);

        (await opening)!.Kind.ShouldBe(HelperSessionEndKind.TimedOut);
        (await opening)!.Code.ShouldBe(HelperFaultCodes.StartTimeout);
        elapsed.ShouldBeInRange(TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(31));
        fake.Process.Disposed.ShouldBeTrue();
    }

    [TestCase("signal", "1.0", HelperFaultCodes.WrongNetwork)]
    [TestCase("whatsapp", "2.0", HelperFaultCodes.UnsupportedContract)]
    public async Task A_hello_with_the_wrong_network_is_rejected_and_not_restarted(string network, string contract, string code)
    {
        var fake = new FakeHelper(hello: FakeHelper.DefaultHello.Replace("\"whatsapp\"", $"\"{network}\"").Replace("\"1.0\"", $"\"{contract}\""));
        await using var session = Session(fake, HelperNetwork.WhatsApp);

        (await session.OpenAsync(CancellationToken.None))!.ShouldBe(new HelperSessionEnd(HelperSessionEndKind.Rejected, code));

        await fake.WaitForTypeAsync("shutdown");
        fake.ReceivedTypes.ShouldBe(["shutdown"]);
        fake.Received.ShouldAllBe(line => !line.Contains(LinkedDeviceTestData.TestKeyBase64, StringComparison.Ordinal));
    }

    [Test]
    public async Task Status_drain_and_unlink_get_their_answers()
    {
        var fake = new FakeHelper();
        await using var session = Session(fake, HelperNetwork.WhatsApp);
        await session.OpenAsync(CancellationToken.None);

        (await session.StatusAsync(CancellationToken.None))!.State.ShouldBe(HelperNetworkState.Idle);
        (await session.DrainAsync(90, CancellationToken.None)).ShouldBe((0, true));
        (await session.UnlinkAsync(CancellationToken.None)).ShouldBe(true);
    }

    [Test]
    public async Task An_unlink_does_not_wait_behind_a_running_drain_and_the_drain_gives_null()
    {
        var fake = new FakeHelper();
        await using var session = Session(fake, HelperNetwork.WhatsApp);
        await session.OpenAsync(CancellationToken.None);
        var respond = fake.Respond;
        fake.Respond = line => FakeHelper.TypeOf(line) == "connect" ? [] : respond(line);
        var drain = session.DrainAsync(90, CancellationToken.None);
        await fake.WaitForTypeAsync("connect");

        var unlinked = await session.UnlinkAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10));

        unlinked.ShouldBe(true);
        (await drain.WaitAsync(TimeSpan.FromSeconds(10))).ShouldBeNull();
    }

    [Test]
    public async Task A_status_queued_behind_a_drain_when_an_unlink_arrives_gives_null_without_being_sent()
    {
        var fake = new FakeHelper();
        await using var session = Session(fake, HelperNetwork.WhatsApp);
        await session.OpenAsync(CancellationToken.None);
        var respond = fake.Respond;
        fake.Respond = line => FakeHelper.TypeOf(line) is "connect" or "status" ? [] : respond(line);
        var drain = session.DrainAsync(90, CancellationToken.None);
        await fake.WaitForTypeAsync("connect");
        var status = session.StatusAsync(CancellationToken.None);

        var unlinked = await session.UnlinkAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10));

        unlinked.ShouldBe(true);
        (await status.WaitAsync(TimeSpan.FromSeconds(10))).ShouldBeNull();
        (await drain.WaitAsync(TimeSpan.FromSeconds(10))).ShouldBeNull();
        fake.ReceivedTypes.ShouldNotContain("status");
    }

    [Test]
    public async Task A_status_without_answer_gives_null_after_its_fake_time()
    {
        var fake = new FakeHelper();
        await using var session = Session(fake, HelperNetwork.WhatsApp);
        await session.OpenAsync(CancellationToken.None);
        fake.Respond = _ => [];

        var status = session.StatusAsync(CancellationToken.None);
        var elapsed = await FakeTimeSteps.AdvanceUntilDoneAsync(_clock, status, TimeSpan.FromSeconds(1), 30);

        (await status).ShouldBeNull();
        elapsed.ShouldBeInRange(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(11));
    }

    [Test]
    public async Task Messages_of_a_drain_are_handled_one_by_one_and_acked_in_order()
    {
        var fake = new FakeHelper();
        await using var session = Session(fake, HelperNetwork.WhatsApp);
        await session.OpenAsync(CancellationToken.None);
        fake.Respond = line => FakeHelper.TypeOf(line) switch
        {
            "connect" => [Line(1, "A1")],
            "ack" when line.Contains("\"seq\":1", StringComparison.Ordinal) => [Line(2, "A2")],
            "ack" => ["{\"t\":\"drained\",\"count\":2,\"completed\":true}"],
            _ => [],
        };

        (await session.DrainAsync(90, CancellationToken.None)).ShouldBe((2, true));

        _handler.Messages.Select(message => message.Seq).ShouldBe([1L, 2L]);
        fake.Received.Where(line => FakeHelper.TypeOf(line) == "ack").ShouldBe(["{\"t\":\"ack\",\"seq\":1}", "{\"t\":\"ack\",\"seq\":2}"]);
        session.Notified.ShouldBe(2);
    }

    [TestCase(LinkedDeviceIntakeOutcome.Duplicate, "{\"t\":\"ack\",\"seq\":1}")]
    [TestCase(LinkedDeviceIntakeOutcome.DroppedByRule, "{\"t\":\"ack\",\"seq\":1}")]
    [TestCase(LinkedDeviceIntakeOutcome.TooOld, "{\"t\":\"ack\",\"seq\":1}")]
    [TestCase(LinkedDeviceIntakeOutcome.Invalid, "{\"t\":\"nack\",\"seq\":1,\"reason\":\"invalid\"}")]
    [TestCase(LinkedDeviceIntakeOutcome.StorageFailed, "{\"t\":\"nack\",\"seq\":1,\"reason\":\"storage\"}")]
    [TestCase(LinkedDeviceIntakeOutcome.AccountGone, "{\"t\":\"nack\",\"seq\":1,\"reason\":\"accountGone\"}")]
    public async Task Each_outcome_gets_its_answer(LinkedDeviceIntakeOutcome outcome, string answer)
    {
        var fake = new FakeHelper();
        await using var session = Session(fake, HelperNetwork.WhatsApp);
        await session.OpenAsync(CancellationToken.None);
        _handler.Outcome = _ => outcome;

        await fake.SendAsync(Line(1, "A1"));
        await fake.WaitForTypeAsync(answer.Contains("nack", StringComparison.Ordinal) ? "nack" : "ack");

        fake.Received.ShouldContain(answer);
        session.Notified.ShouldBe(0);
    }

    [Test]
    public async Task Shutdown_sends_shutdown_and_ends_the_session_as_stopped()
    {
        var fake = new FakeHelper();
        var session = Session(fake, HelperNetwork.WhatsApp);
        await session.OpenAsync(CancellationToken.None);

        await session.ShutdownAsync();

        fake.ReceivedTypes[^1].ShouldBe("shutdown");
        (await session.Completion).Kind.ShouldBe(HelperSessionEndKind.Stopped);
        _observer.Events.OfType<HelperSessionEnd>().Single().Kind.ShouldBe(HelperSessionEndKind.Stopped);
    }

    [Test]
    public async Task A_shutdown_of_a_session_that_ended_already_writes_nothing_and_logs_nothing()
    {
        var fake = new FakeHelper();
        var session = Session(fake, HelperNetwork.WhatsApp);
        await session.OpenAsync(CancellationToken.None);
        await session.ShutdownAsync();
        var written = fake.Received.Count;

        await session.ShutdownAsync();

        fake.Received.Count.ShouldBe(written);
        _logs.Messages.ShouldNotContain(message => message.Contains(HelperFaultCodes.StdinBroken, StringComparison.Ordinal));
    }

    [Test]
    public async Task A_helper_that_ignores_shutdown_is_signalled_and_killed_after_its_graces()
    {
        var fake = new FakeHelper { ExitOnShutdown = false };
        var session = Session(fake, HelperNetwork.WhatsApp);
        await session.OpenAsync(CancellationToken.None);
        fake.Respond = _ => [];

        var second = TimeSpan.FromSeconds(1);
        var timersBefore = _clock.TimersCreated;

        var stopping = session.ShutdownAsync();

        // The limits of the idle wait, of the shutdown write and of the first grace.
        await FakeTimeSteps.TimersCreatedAsync(_clock, timersBefore + 3);
        _clock.Advance(TimeSpan.FromSeconds(CogiArt.Auditus.Api.Application.Constants.LinkedDeviceDefaults.ShutdownGraceSeconds) - second);
        fake.Process.TerminateSignalled.ShouldBeFalse();
        _clock.Advance(second);
        await FakeTimeSteps.TimersCreatedAsync(_clock, timersBefore + 4);
        (fake.Process.TerminateSignalled, fake.Process.Disposed).ShouldBe((true, false));
        _clock.Advance(TimeSpan.FromSeconds(CogiArt.Auditus.Api.Application.Constants.LinkedDeviceDefaults.TerminateGraceSeconds) - second);
        (stopping.IsCompleted, fake.Process.Disposed).ShouldBe((false, false));
        _clock.Advance(second);
        await stopping.WaitAsync(TimeSpan.FromSeconds(10));
        fake.Process.Disposed.ShouldBeTrue();
    }

    internal static string Line(long seq, string messageId) =>
        "{\"t\":\"message\",\"seq\":" + seq + ",\"externalId\":\"" + LinkedDeviceTestData.AnnaKey + ":" + messageId + "\",\"chat\":{\"key\":\""
        + LinkedDeviceTestData.AnnaKey + "\",\"kind\":\"direct\",\"label\":\"Anna\"},\"sender\":{\"key\":\"" + LinkedDeviceTestData.AnnaKey
        + "\",\"name\":\"Anna\",\"nameSource\":\"contact\",\"isBot\":false},\"context\":\"directMessage\",\"sentUtc\":\"2026-11-28T08:05:00Z\","
        + "\"serverUtc\":\"2026-11-28T08:05:01Z\",\"flags\":{\"disappearing\":false,\"viewOnce\":false,\"restricted\":false,\"fromMe\":false},"
        + "\"contentKind\":\"text\",\"previewSource\":\"" + LinkedDeviceTestData.PreviewMarker + "\"}";

    private HelperSession Session(FakeHelper fake, HelperNetwork network) => new(
        fake.Process,
        new HelperSessionStart(Guid.NewGuid(), network, "/data/store.db", LinkedDeviceTestData.TestKey, LinkedDeviceTestData.TestKey, true),
        _handler, _observer, _clock, new CapturingLogger<HelperSession>(_logs));
}
