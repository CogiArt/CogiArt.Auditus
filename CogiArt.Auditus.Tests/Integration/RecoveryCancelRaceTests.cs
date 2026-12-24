// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// The cancel of the recovery way against what a session of that way does at the same moment, on the real database: the cancel is held
/// right before its commit, the other request has to wait for it and then finds nothing to act on.
/// </summary>
[TestFixture]
[NonParallelizable]
public class RecoveryCancelRaceTests
{
    private static readonly DateTime Now = new(2026, 12, 24, 8, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        await using var context = TestDatabase.CreateContext();
        context.OwnerAccounts.Add(new OwnerAccount
        {
            Id = SingleRowIds.OwnerAccount, PasswordHash = "recovery-race-hash", CreatedUtc = Now, PasswordChangedUtc = Now,
        });
        await context.SaveChangesAsync();
    }

    [TearDown]
    public Task TearDown() => TestDatabase.RemoveOwnerAsync();

    [Test]
    public async Task A_released_change_used_next_to_a_cancel_is_not_released_any_more()
    {
        var restricted = await ActingSession.SeedAsync(Now);
        await using (var context = TestDatabase.CreateContext())
        {
            (await new PendingSecurityChangeRepository(context).AnnounceAsync(
                SignInEventKind.PasswordChange, Guid.Empty, restricted, Now, CancellationToken.None)).ShouldNotBeNull();
        }

        var released = Now.AddHours(RecoveryRestrictionDefaults.WaitHours + 1);

        var used = await SignOutEverywhereRace.RunHeldAsync(
            context => new PendingSecurityChangeRepository(context).CancelAllAsync(released, null, true, CancellationToken.None),
            async () =>
            {
                await using var context = TestDatabase.CreateContext();
                return await new PendingSecurityChangeRepository(context)
                    .ConsumeAsync(SignInEventKind.PasswordChange, Guid.Empty, released, CancellationToken.None);
            });

        used.ShouldBeFalse();
    }

    [Test]
    public async Task A_sign_in_on_the_recovery_way_next_to_a_cancel_opens_no_session()
    {
        var read = await ActingSession.VersionAsync();

        var opened = await SignOutEverywhereRace.RunHeldAsync(
            context => new PendingSecurityChangeRepository(context).CancelAllAsync(Now, null, true, CancellationToken.None),
            async () =>
            {
                await using var context = TestDatabase.CreateContext();
                return await new OwnerSessionRepository(context)
                    .AddAsync(RestrictedSession(), read, OwnerSessionDefaults.MaxActive, null, CancellationToken.None);
            });

        opened.ShouldBeFalse();
        await using var check = TestDatabase.CreateContext();
        (await check.OwnerSessions.CountAsync(OwnerSession.ActiveAt(Now))).ShouldBe(0);
    }

    private static OwnerSession RestrictedSession() => new()
    {
        Id = Guid.NewGuid(),
        OwnerId = SingleRowIds.OwnerAccount,
        TokenHash = OwnerSessionTokens.New().Hash,
        AuthMethod = OwnerAuthMethod.PasswordRecoveryCode,
        RecoveryRestricted = true,
        CreatedUtc = Now,
        LastSeenUtc = Now,
        AuthenticatedUtc = Now,
        IdleExpiresUtc = Now.AddHours(OwnerSessionDefaults.IdleHours),
        AbsoluteExpiresUtc = Now.AddDays(OwnerSessionDefaults.AbsoluteDays),
        DevicePlatform = DevicePlatform.Windows,
        DeviceBrowser = DeviceBrowser.Edge,
    };
}
