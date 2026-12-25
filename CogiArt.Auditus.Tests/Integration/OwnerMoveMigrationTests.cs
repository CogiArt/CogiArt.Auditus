// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>The way back of the migration for the move removes the rows the earlier checks refuse, and only those.</summary>
[TestFixture]
[NonParallelizable]
public class OwnerMoveMigrationTests
{
    private const string MigrationBefore = "20261225011613_SharedSignIn";

    private static readonly DateTime Now = new(2026, 12, 25, 8, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await context.GetService<IMigrator>().MigrateAsync();
        }

        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
    }

    [Test]
    public async Task The_way_back_keeps_what_the_earlier_release_knows()
    {
        await using var context = TestDatabase.CreateContext();
        context.OwnerAccounts.Add(new OwnerAccount
        {
            Id = SingleRowIds.OwnerAccount, PasswordHash = "stored-hash", CreatedUtc = Now, PasswordChangedUtc = Now,
        });
        context.SignInEvents.AddRange(
            NewEvent(SignInEventKind.SignIn, OwnerAuthMethod.House),
            NewEvent(SignInEventKind.SignIn, OwnerAuthMethod.EmergencyLink),
            NewEvent(SignInEventKind.EmergencyLinkCreated, null));
        await context.SaveChangesAsync();
        var derived = await ActingSession.SeedAsync(Now);
        var emergency = await ActingSession.SeedAsync(Now);
        await SetMethodAsync(derived, OwnerAuthMethod.House);
        await SetMethodAsync(emergency, OwnerAuthMethod.EmergencyLink);

        await context.GetService<IMigrator>().MigrateAsync(MigrationBefore);

        (await context.OwnerSessions.Select(session => session.Id).ToListAsync()).ShouldBe([derived]);
        (await context.SignInEvents.Select(row => row.Method).ToListAsync()).ShouldBe([OwnerAuthMethod.House]);

        async Task SetMethodAsync(Guid id, OwnerAuthMethod method) =>
            await context.OwnerSessions.Where(session => session.Id == id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.AuthMethod, method));
    }

    private static SignInEvent NewEvent(SignInEventKind kind, OwnerAuthMethod? method) => new()
    {
        Id = Guid.NewGuid(), OccurredUtc = Now, Kind = kind, Outcome = SignInEventOutcome.Succeeded, Method = method,
        DevicePlatform = DevicePlatform.Unknown, DeviceBrowser = DeviceBrowser.Other,
    };
}
