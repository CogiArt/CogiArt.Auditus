// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Repositories;
using CogiArt.Common.Api.AppLink.Source;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// A waiting link code and a waiting pairing code of the browser extension end with every change that ends a session or raises the
/// credential version, on the real database. A connected app and a paired browser extension stay.
/// </summary>
[TestFixture]
public class WaitingAppLinkCodeVoidTests
{
    private const string Secret = "protected-secret";
    private const string Connected = "connected app";
    private const long Step = 10;

    private static readonly DateTime Now = new(2026, 12, 24, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Later = Now.AddMinutes(5);

    private Guid _sessionId;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        await using (var context = TestDatabase.CreateContext())
        {
            context.OwnerAccounts.Add(new OwnerAccount
            {
                Id = SingleRowIds.OwnerAccount, PasswordHash = "waiting-code-hash", CreatedUtc = Now, PasswordChangedUtc = Now,
            });
            await context.SaveChangesAsync();
        }

        _sessionId = await ActingSession.SeedAsync(Now);
    }

    [TearDown]
    public async Task TearDown()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
    }

    [Test]
    public async Task Ending_a_single_session_ends_the_waiting_code()
    {
        var other = await ActingSession.SeedAsync(Now);
        var version = await ActingSession.VersionAsync();
        await SeedLinksAsync();
        await using (var context = TestDatabase.CreateContext())
        {
            (await new OwnerSessionRepository(context).RevokeAsync(other, Later, CancellationToken.None)).ShouldBeTrue();
        }

        await ShouldHaveOnlyTheConnectedAppAsync();
        (await ActingSession.VersionAsync()).ShouldBe(version);
    }

    [Test]
    public async Task Switching_the_authenticator_on_ends_the_waiting_code()
    {
        await SeedLinksAsync();
        await EnableAsync();

        await ShouldHaveOnlyTheConnectedAppAsync();
    }

    [Test]
    public async Task Switching_the_authenticator_off_ends_the_waiting_code()
    {
        await EnableAsync();
        await SeedLinksAsync();
        await using (var context = TestDatabase.CreateContext())
        {
            (await new OwnerSecondFactorRepository(context).DisableTotpAsync(
                Later, _sessionId, await ActingSession.VersionAsync(), CancellationToken.None)).ShouldBeTrue();
        }

        await ShouldHaveOnlyTheConnectedAppAsync();
    }

    [Test]
    public async Task New_recovery_codes_end_the_waiting_code()
    {
        await SeedLinksAsync();
        await using (var context = TestDatabase.CreateContext())
        {
            (await new OwnerSecondFactorRepository(context).ReplaceRecoveryCodesAsync(
                [], false, _sessionId, await ActingSession.VersionAsync(), Later, CancellationToken.None)).ShouldBeTrue();
        }

        await ShouldHaveOnlyTheConnectedAppAsync();
    }

    [Test]
    public async Task Removing_a_passkey_ends_the_waiting_code()
    {
        await EnableAsync();
        var passkey = new OwnerPasskey
        {
            Id = Guid.NewGuid(), OwnerId = SingleRowIds.OwnerAccount, CredentialId = [1], PublicKey = [1], Label = "key", CreatedUtc = Now,
        };
        await using (var context = TestDatabase.CreateContext())
        {
            context.OwnerPasskeys.Add(passkey);
            await context.SaveChangesAsync();
        }

        await SeedLinksAsync();
        await using (var context = TestDatabase.CreateContext())
        {
            (await new OwnerPasskeyRepository(context).RemoveAsync(
                passkey.Id, Later, _sessionId, await ActingSession.VersionAsync(), CancellationToken.None)).ShouldBe(PasskeyRemoval.Removed);
        }

        await ShouldHaveOnlyTheConnectedAppAsync();
    }

    [Test]
    public async Task Cancelling_the_recovery_way_ends_the_waiting_code()
    {
        await SeedLinksAsync();
        await using (var context = TestDatabase.CreateContext())
        {
            await new PendingSecurityChangeRepository(context).CancelAllAsync(Later, null, true, CancellationToken.None);
        }

        await ShouldHaveOnlyTheConnectedAppAsync();
    }

    [Test]
    public async Task Signing_out_everywhere_ends_the_waiting_codes()
    {
        await SeedLinksAsync();
        await using (var context = TestDatabase.CreateContext())
        {
            await new OwnerSessionRepository(context).RevokeAllAsync(Later, CancellationToken.None);
        }

        await ShouldHaveOnlyTheConnectedAppAsync();
    }

    [Test]
    public async Task A_password_change_ends_the_waiting_codes()
    {
        await SeedLinksAsync();
        await using (var context = TestDatabase.CreateContext())
        {
            (await new OwnerAccountRepository(context).SavePasswordAsync(
                "another-hash", Later, _sessionId, await ActingSession.VersionAsync(), CancellationToken.None)).ShouldBeTrue();
        }

        await ShouldHaveOnlyTheConnectedAppAsync();
    }

    private async Task EnableAsync()
    {
        await using var context = TestDatabase.CreateContext();
        (await new OwnerSecondFactorRepository(context).EnableTotpAsync(
            Secret, Step, Now, [], _sessionId, await ActingSession.VersionAsync(), CancellationToken.None)).ShouldBeTrue();
    }

    private static async Task SeedLinksAsync()
    {
        await using var context = TestDatabase.CreateContext();
        context.Set<AppLinkClient>().AddRange(
            new AppLinkClient
            {
                Id = Guid.NewGuid(), Label = "waiting", State = AppLinkClientState.Waiting, CodeHash = new string('a', 64),
                ProtectedCodeSecret = "protected-code-secret", CodeExpiresUtc = Later.AddMinutes(10), AllowedSections = "ai-providers",
                CreatedUtc = Now,
            },
            new AppLinkClient
            {
                Id = Guid.NewGuid(), Label = Connected, State = AppLinkClientState.Active, TokenHash = new string('b', 64),
                ProtectedLinkKey = "protected-link-key", AllowedSections = "ai-providers", CreatedUtc = Now,
            });
        context.VaultDevices.Add(new VaultDevice
        {
            Id = Guid.NewGuid(), Name = Connected, TokenHash = new string('c', 64), Origin = "chrome-extension://" + new string('a', 32),
            CreatedUtc = Now,
        });
        await context.SaveChangesAsync();
        await new ChannelVaultRepository(context).SetPairingCodeAsync(new string('d', 64), Later.AddMinutes(10), Now, CancellationToken.None);
    }

    private static async Task ShouldHaveOnlyTheConnectedAppAsync()
    {
        await using var context = TestDatabase.CreateContext();
        (await context.Set<AppLinkClient>().AsNoTracking().Select(link => link.Label).ToListAsync()).ShouldBe([Connected]);
        (await context.ChannelVaults.Select(vault => vault.PairingCodeHash).SingleAsync()).ShouldBeNull();
        (await context.VaultDevices.CountAsync(device => device.RevokedUtc == null)).ShouldBe(1);
    }
}
