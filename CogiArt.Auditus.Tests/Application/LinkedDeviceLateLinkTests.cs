// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Concurrency;
using CogiArt.Auditus.Api.Infrastructure.LinkedDevices;
using CogiArt.Auditus.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// The phone can have linked the device before the helper's report arrives: a link that ends without that report is final at once,
/// keeps its helper beside it until the helper says how the link went, and unlinks a device that is reported then. The wait is
/// bounded and Auditus stopping ends it.
/// </summary>
[TestFixture]
public class LinkedDeviceLateLinkTests
{
    private static readonly TimeSpan RealLimit = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan Step = TimeSpan.FromSeconds(1);

    private ILinkedDeviceHelpers _helpers = null!;
    private ILinkedDeviceLinkSession _session = null!;
    private ILinkSessionListener _listener = null!;
    private InMemoryPendingLinkStore _store = null!;
    private ManualTimeProvider _clock = null!;
    private LinkedDeviceLinking _linking = null!;

    [SetUp]
    public void SetUp()
    {
        _helpers = Substitute.For<ILinkedDeviceHelpers>();
        _session = Substitute.For<ILinkedDeviceLinkSession>();
        _session.UnlinkAsync(Arg.Any<CancellationToken>()).Returns(true);
        _helpers.StartLinkSessionAsync(Arg.Any<LinkSessionRequest>(), Arg.Do<ILinkSessionListener>(listener => _listener = listener), Arg.Any<CancellationToken>())
            .Returns(new LinkSessionOpening(_session, null));
        _store = new InMemoryPendingLinkStore();
        _clock = new ManualTimeProvider(new DateTimeOffset(2026, 11, 28, 9, 0, 0, TimeSpan.Zero));
        _linking = new LinkedDeviceLinking(
            Substitute.For<IServiceScopeFactory>(), _helpers, _store, Substitute.For<ISecretProtector>(), new MailboxCreationLock(),
            new LinkedDeviceLock(_clock), _clock, new CapturingLogger<LinkedDeviceLinking>(new LogCapture()));
    }

    [TearDown]
    public async Task TearDown()
    {
        await _linking.EndAllAsync();
        await _session.DisposeAsync();
    }

    [Test]
    public async Task A_cancel_is_final_at_once_and_a_device_reported_afterwards_is_unlinked()
    {
        var link = await StartAsync(HelperNetwork.Signal);

        (await _linking.CancelAsync(link.Id)).ShouldBeTrue();

        link.FailureReason.ShouldBe(LinkFailureReason.Cancelled);
        await _session.DidNotReceive().DisposeAsync();
        await ReportLinkedAsync();
        await link.Retirement!.WaitAsync(RealLimit);
        await _session.Received(1).UnlinkAsync(Arg.Any<CancellationToken>());
        await _session.Received(1).DisposeAsync();
        _helpers.Received(1).EndLink(link.AccountId, link.Id);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task The_removal_of_the_account_answers_whether_the_late_device_was_unlinked(bool confirmed)
    {
        _session.UnlinkAsync(Arg.Any<CancellationToken>()).Returns(confirmed);
        var link = await StartAsync(HelperNetwork.Signal);

        var ending = _linking.EndLinksOfAccountAsync(link.AccountId);
        ending.IsCompleted.ShouldBeFalse();
        await ReportLinkedAsync();

        (await ending.WaitAsync(RealLimit)).ShouldBe(confirmed);
        await _session.Received(1).UnlinkAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_whatsapp_device_reported_after_the_cancelled_answer_is_unlinked()
    {
        var link = await StartAsync(HelperNetwork.WhatsApp);
        await _linking.CancelAsync(link.Id);

        await _listener.OnFailedAsync(LinkFailureReason.Cancelled);
        await ReportLinkedAsync();
        await link.Retirement!.WaitAsync(RealLimit);

        await _session.Received(1).UnlinkAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_silent_helper_is_closed_after_the_wait_without_an_unlink()
    {
        var link = await StartAsync(HelperNetwork.Signal);
        await _linking.CancelAsync(link.Id);

        var elapsed = await FakeTimeSteps.AdvanceUntilDoneAsync(_clock, link.Retirement!, Step, 2 * LinkedDeviceDefaults.LinkOutcomeWaitSeconds);

        elapsed.ShouldBeGreaterThanOrEqualTo(TimeSpan.FromSeconds(LinkedDeviceDefaults.LinkOutcomeWaitSeconds));
        await _session.DidNotReceive().UnlinkAsync(Arg.Any<CancellationToken>());
        await _session.Received(1).DisposeAsync();
    }

    [Test]
    public async Task Auditus_stopping_does_not_wait_for_a_silent_helper()
    {
        var link = await StartAsync(HelperNetwork.Signal);
        await _linking.CancelAsync(link.Id);

        await _linking.EndAllAsync().WaitAsync(RealLimit);

        await _session.Received(1).DisposeAsync();
    }

    private async Task<PendingLink> StartAsync(HelperNetwork network)
    {
        var input = new StartLinkInput { Network = network, Method = LinkMethod.Qr, NotBusinessConfirmed = true };
        return _store.Find((await _linking.StartAsync(input, CancellationToken.None)).LinkId!.Value)!;
    }

    private Task ReportLinkedAsync() => _listener.OnLinkedAsync(new LinkedDeviceSelf("self", "Owner", "42"));
}
