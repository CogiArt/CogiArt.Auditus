// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>The way back of the migration for the rows of the notices removes those rows, and only those.</summary>
[TestFixture]
[NonParallelizable]
public class SignInNoticeRowsMigrationTests
{
    private const string MigrationBefore = "20261229064712_KeptConversationRetention";

    private static readonly DateTime Now = new(2026, 12, 30, 8, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [TearDown]
    public async Task TearDown()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await context.GetService<IMigrator>().MigrateAsync();
        }

        await TestDatabase.ResetAsync();
    }

    [Test]
    public async Task The_way_back_keeps_what_the_earlier_release_knows()
    {
        await using var context = TestDatabase.CreateContext();
        var kinds = Enum.GetValues<SignInEventKind>().Where(kind => kind >= SignInEventKind.SignInTakenBack);
        context.SignInEvents.AddRange(kinds.Select(NewEvent));
        await context.SaveChangesAsync();

        await context.GetService<IMigrator>().MigrateAsync(MigrationBefore);

        (await context.SignInEvents.Select(row => row.Kind).ToListAsync()).ShouldBe([SignInEventKind.SignInTakenBack]);
    }

    private static SignInEvent NewEvent(SignInEventKind kind) => new()
    {
        Id = Guid.NewGuid(), OccurredUtc = Now, Kind = kind, Outcome = SignInEventOutcome.Succeeded,
        DevicePlatform = DevicePlatform.Unknown, DeviceBrowser = DeviceBrowser.Other,
    };
}
