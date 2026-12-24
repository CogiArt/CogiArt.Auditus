// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Exceptions;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// A change of the access data is written only for an active acting session and for the credential version the request read. Each of
/// the two conditions is tested on its own, on the real database.
/// </summary>
[TestFixture]
public class OwnerChangeActingSessionTests
{
    private const string Password = "password";
    private const string TotpOn = "totp-on";
    private const string TotpOff = "totp-off";
    private const string PasskeyRemoved = "passkey-removed";
    private const string NewRecoveryCodes = "new-recovery-codes";
    private const string FirstCodeHash = "first-recovery-code";
    private const string FirstHash = "acting-session-first-hash";
    private const string ProtectedSecret = "protected-secret";

    private static readonly DateTime Now = new(2026, 12, 5, 8, 0, 0, DateTimeKind.Utc);
    private static readonly Guid PasskeyId = Guid.Parse("7b0c4f3a-2d7e-4b8e-9a53-2f4c1d6e8a10");

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
    }

    [TearDown]
    public Task TearDown() => TestDatabase.RemoveOwnerAsync();

    [TestCase(Password)]
    [TestCase(TotpOn)]
    [TestCase(TotpOff)]
    [TestCase(PasskeyRemoved)]
    [TestCase(NewRecoveryCodes)]
    public async Task A_session_that_ended_changes_nothing(string change)
    {
        await SeedAsync(change);
        var acting = await ActingSession.SeedAsync(Now);
        var read = await ActingSession.VersionAsync();
        await using (var context = TestDatabase.CreateContext())
        {
            await context.OwnerSessions.Where(session => session.Id == acting)
                .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.RevokedUtc, Now));
        }

        (await ApplyAsync(change, acting, read)).ShouldBeFalse();

        await ShouldBeUnchangedAsync(change, read);
    }

    [TestCase(Password)]
    [TestCase(TotpOn)]
    [TestCase(TotpOff)]
    [TestCase(PasskeyRemoved)]
    [TestCase(NewRecoveryCodes)]
    public async Task A_version_that_moved_since_the_request_read_it_changes_nothing(string change)
    {
        await SeedAsync(change);
        var acting = await ActingSession.SeedAsync(Now);
        var read = await ActingSession.VersionAsync();
        await using (var context = TestDatabase.CreateContext())
        {
            await context.OwnerAccounts.ExecuteUpdateAsync(
                setters => setters.SetProperty(owner => owner.CredentialVersion, owner => owner.CredentialVersion + 1));
        }

        await Should.ThrowAsync<AccessDataMovedException>(() => ApplyAsync(change, acting, read));

        await ShouldBeUnchangedAsync(change, read + 1);
    }

    private static async Task<bool> ApplyAsync(string change, Guid acting, long read)
    {
        await using var context = TestDatabase.CreateContext();
        switch (change)
        {
            case Password:
                return await new OwnerAccountRepository(context).SavePasswordAsync("second-hash", Now, acting, read, CancellationToken.None);
            case TotpOn:
                return await new OwnerSecondFactorRepository(context)
                    .EnableTotpAsync(ProtectedSecret, 1, Now, [], acting, read, CancellationToken.None);
            case TotpOff:
                return await new OwnerSecondFactorRepository(context).DisableTotpAsync(Now, acting, read, CancellationToken.None);
            case NewRecoveryCodes:
                return await new OwnerSecondFactorRepository(context)
                    .ReplaceRecoveryCodesAsync([], false, acting, read, Now, CancellationToken.None);
            default:
                var removal = await new OwnerPasskeyRepository(context)
                    .RemoveAsync(PasskeyId, Now, acting, read, false, CancellationToken.None);
                removal.ShouldBeOneOf(PasskeyRemoval.Removed, PasskeyRemoval.SessionEnded);
                return removal == PasskeyRemoval.Removed;
        }
    }

    private static async Task SeedAsync(string change)
    {
        await using var context = TestDatabase.CreateContext();
        var totp = change == TotpOff;
        context.OwnerAccounts.Add(new OwnerAccount
        {
            Id = SingleRowIds.OwnerAccount,
            PasswordHash = FirstHash,
            CreatedUtc = Now,
            PasswordChangedUtc = Now,
            ProtectedTotpSecret = totp ? ProtectedSecret : null,
            TotpEnrolledUtc = totp ? Now : null,
        });
        context.OwnerPasskeys.Add(new OwnerPasskey
        {
            Id = PasskeyId,
            OwnerId = SingleRowIds.OwnerAccount,
            CredentialId = [1],
            PublicKey = [1],
            Label = "test passkey",
            CreatedUtc = Now,
        });
        context.OwnerRecoveryCodes.Add(new OwnerRecoveryCode
        {
            Id = Guid.NewGuid(), OwnerId = SingleRowIds.OwnerAccount, CodeHash = FirstCodeHash, CreatedUtc = Now,
        });
        await context.SaveChangesAsync();
    }

    private static async Task ShouldBeUnchangedAsync(string change, long version)
    {
        await using var context = TestDatabase.CreateContext();
        var owner = await context.OwnerAccounts.AsNoTracking().SingleAsync();
        owner.PasswordHash.ShouldBe(FirstHash);
        owner.HasTotp.ShouldBe(change == TotpOff);
        owner.CredentialVersion.ShouldBe(version);
        (await context.OwnerPasskeys.CountAsync()).ShouldBe(1);
        (await context.OwnerRecoveryCodes.Select(code => code.CodeHash).ToListAsync()).ShouldBe([FirstCodeHash]);
    }
}
