// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Handlers;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Application.Vault;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Auditus.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// A pairing of the browser extension beside a reset: the code is used before the device is stored, so a reset that runs in between
/// finds neither. The code repository is real and runs the reset right after it used the code.
/// </summary>
[TestFixture]
public class VaultPairingResetRaceTests
{
    private const string Code = "ABCD-EFGH";
    private const string Origin = "chrome-extension://abcdefghijklmnopabcdefghijklmnop";

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        await TestDatabase.RemoveOwnerAsync();
        await TestDatabase.ResetAsync();
    }

    [TestCase(null)]
    [TestCase(OwnDoorMarks.AtHouse)]
    public async Task A_reset_between_the_code_and_the_device_leaves_no_paired_extension(string? mark)
    {
        var now = DateTime.UtcNow;
        await using (var context = TestDatabase.CreateContext())
        {
            context.OwnerAccounts.Add(new OwnerAccount
            {
                Id = SingleRowIds.OwnerAccount, PasswordHash = "pairing-race-hash", CreatedUtc = now, PasswordChangedUtc = now,
                OwnDoorMark = mark, MoveNumber = mark is null ? null : Guid.NewGuid(),
            });
            await context.SaveChangesAsync();
            await new ChannelVaultRepository(context).SetPairingCodeAsync(
                VaultSecretGenerator.HashPairingCode(VaultSecretGenerator.NormalizePairingCode(Code)!), now.AddMinutes(5), now,
                CancellationToken.None);
        }

        await using var pairing = TestDatabase.CreateContext();
        var real = new ChannelVaultRepository(pairing);
        var vaults = Substitute.For<IChannelVaultRepository>();
        vaults.ConsumePairingCodeAsync(default!, default, default).ReturnsForAnyArgs(async call =>
        {
            var used = await real.ConsumePairingCodeAsync(call.ArgAt<string>(0), call.ArgAt<DateTime>(1), CancellationToken.None);
            await using var context = TestDatabase.CreateContext();
            await new OwnerReset(context).ResetAsync(DateTime.UtcNow, false, CancellationToken.None);
            return used;
        });
        var handler = new ExchangeVaultPairingCodeCommandHandler(
            vaults, new VaultDeviceRepository(pairing), new OwnerAccountRepository(pairing), TimeProvider.System);

        var outcome = await handler.Handle(
            new ExchangeVaultPairingCodeCommand(new VaultPairInput { Code = Code, DeviceName = "laptop" }, Origin), CancellationToken.None);

        outcome.Result.ShouldBe(ExchangeVaultPairingCodeResult.CodeInvalid);
        outcome.Issued.ShouldBeNull();
        await using var check = TestDatabase.CreateContext();
        (await check.VaultDevices.CountAsync(device => device.RevokedUtc == null)).ShouldBe(0);
    }
}
