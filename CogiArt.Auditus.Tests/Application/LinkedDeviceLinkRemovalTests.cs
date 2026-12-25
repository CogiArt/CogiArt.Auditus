// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Concurrency;
using CogiArt.Auditus.Api.Infrastructure.LinkedDevices;
using CogiArt.Auditus.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// The removal of an account ends its pending links: a link whose helper has not reported a linked device is cancelled, one whose
/// helper has reported it (the moment before the result is stored) is unlinked, never cancelled; either way the link ends as
/// Cancelled, its helper is ended and the supervisor deletes its folder. Links of other accounts are not touched.
/// </summary>
[TestFixture]
public class LinkedDeviceLinkRemovalTests
{
    private ILinkedDeviceHelpers _helpers = null!;
    private ILinkedDeviceLinkSession _session = null!;
    private InMemoryPendingLinkStore _store = null!;
    private LinkedDeviceLinking _linking = null!;

    [SetUp]
    public void SetUp()
    {
        _helpers = Substitute.For<ILinkedDeviceHelpers>();
        _session = Substitute.For<ILinkedDeviceLinkSession>();
        ILinkSessionListener? listener = null;
        _helpers.StartLinkSessionAsync(Arg.Any<LinkSessionRequest>(), Arg.Do<ILinkSessionListener>(given => listener = given), Arg.Any<CancellationToken>())
            .Returns(new LinkSessionOpening(_session, null));
        _session.CancelAsync().Returns(_ => listener!.OnFailedAsync(LinkFailureReason.Cancelled));
        _store = new InMemoryPendingLinkStore();
        var clock = new ManualTimeProvider(new DateTimeOffset(2026, 11, 28, 9, 0, 0, TimeSpan.Zero));
        _linking = new LinkedDeviceLinking(
            Substitute.For<IServiceScopeFactory>(), _helpers, _store, Substitute.For<ISecretProtector>(), new MailboxCreationLock(),
            new LinkedDeviceLock(clock), clock, new CapturingLogger<LinkedDeviceLinking>(new LogCapture()));
    }

    [TearDown]
    public async Task TearDown() => await _session.DisposeAsync();

    [TestCase(false)]
    [TestCase(true)]
    public async Task A_pending_link_of_the_removed_account_is_cancelled_or_its_new_device_unlinked(bool linkedReported)
    {
        var link = _store.Find((await StartAsync()).LinkId!.Value)!;
        if (linkedReported)
        {
            link.MarkLinked();
        }

        await _linking.EndLinksOfAccountAsync(link.AccountId);

        await _session.Received(linkedReported ? 1 : 0).UnlinkAsync(Arg.Any<CancellationToken>());
        await _session.Received(linkedReported ? 0 : 1).CancelAsync();
        await _session.Received(1).DisposeAsync();
        _helpers.Received(1).EndLink(link.AccountId, link.Id);
        (link.Phase, link.FailureReason).ShouldBe((LinkPhase.Failed, LinkFailureReason.Cancelled));
    }

    [Test]
    public async Task A_pending_link_of_another_account_is_not_touched()
    {
        var link = _store.Find((await StartAsync()).LinkId!.Value)!;

        await _linking.EndLinksOfAccountAsync(Guid.NewGuid());

        _session.ReceivedCalls().ShouldBeEmpty();
        link.IsFinished.ShouldBeFalse();
    }

    private Task<StartLinkOutcome> StartAsync() =>
        _linking.StartAsync(new StartLinkInput { Network = HelperNetwork.Signal, Method = LinkMethod.Qr }, CancellationToken.None);
}
