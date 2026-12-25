// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>The way back of the migration for the log of a move removes the rows the earlier checks refuse, and only those.</summary>
[TestFixture]
[NonParallelizable]
public class SignInMoveEventsMigrationTests
{
    private const string MigrationBefore = "20261225021317_OwnerMove";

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
        context.SignInEvents.AddRange(
            NewEvent(SignInEventKind.EmergencyLinkCreated),
            NewEvent(SignInEventKind.SignInMoveBegun),
            NewEvent(SignInEventKind.SignInMoveAborted),
            NewEvent(SignInEventKind.SignInHandedOver),
            NewEvent(SignInEventKind.SignInHandedOverAtStart),
            NewEvent(SignInEventKind.SignInTakenBack));
        await context.SaveChangesAsync();

        await context.GetService<IMigrator>().MigrateAsync(MigrationBefore);

        (await context.SignInEvents.Select(row => row.Kind).ToListAsync()).ShouldBe([SignInEventKind.EmergencyLinkCreated]);
    }

    private static SignInEvent NewEvent(SignInEventKind kind) => new()
    {
        Id = Guid.NewGuid(), OccurredUtc = Now, Kind = kind, Outcome = SignInEventOutcome.Succeeded,
        DevicePlatform = DevicePlatform.Unknown, DeviceBrowser = DeviceBrowser.Other,
    };
}
