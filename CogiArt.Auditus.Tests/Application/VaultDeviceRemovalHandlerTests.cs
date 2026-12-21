// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Handlers;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Enums;
using NSubstitute;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// The removal of a paired browser against a fake repository: the handler deletes only through the conditional removal of a revoked
/// device and answers what the repository found (removed, still active, unknown), never by a revocation of its own.
/// </summary>
[TestFixture]
public sealed class VaultDeviceRemovalHandlerTests
{
    private IVaultDeviceRepository _devices = null!;

    [SetUp]
    public void SetUp() => _devices = Substitute.For<IVaultDeviceRepository>();

    [TestCase(RemoveVaultDeviceResult.Removed)]
    [TestCase(RemoveVaultDeviceResult.StillActive)]
    [TestCase(RemoveVaultDeviceResult.NotFound)]
    public async Task The_removal_answers_what_the_conditional_delete_found(RemoveVaultDeviceResult found)
    {
        var id = Guid.NewGuid();
        _devices.RemoveRevokedAsync(id, Arg.Any<CancellationToken>()).Returns(found);

        var result = await new RemoveVaultDeviceCommandHandler(_devices).Handle(new RemoveVaultDeviceCommand(id), CancellationToken.None);

        result.ShouldBe(found);
        await _devices.Received(1).RemoveRevokedAsync(id, Arg.Any<CancellationToken>());
        await _devices.DidNotReceive().RevokeAsync(Arg.Any<Guid>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>());
    }
}
