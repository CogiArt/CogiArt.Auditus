// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// <c>owner_account.own_door_mark</c> on the real database: a row inserted without naming the column (as a program version without it
/// does) has an open door, and a stored value is read back with the owner row and closes it.
/// </summary>
[TestFixture]
public class OwnDoorMarkTests
{
    private const string Hash = "own-door-hash";
    private const string Mark = "closed";

    private static readonly DateTime Now = new(2026, 12, 24, 8, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        await using var context = TestDatabase.CreateContext();
        await context.Database.ExecuteSqlAsync(
            $"INSERT INTO owner_account (id, password_hash, created_utc, password_changed_utc) VALUES ({SingleRowIds.OwnerAccount}, {Hash}, {Now}, {Now})");
    }

    [TearDown]
    public Task TearDown() => TestDatabase.RemoveOwnerAsync();

    [Test]
    public async Task A_row_inserted_without_the_column_has_an_open_door()
    {
        await using var context = TestDatabase.CreateContext();

        var owner = await new OwnerAccountRepository(context).FindAsync(CancellationToken.None);

        OwnDoor.IsOpen(owner!).ShouldBeTrue();
    }

    [Test]
    public async Task A_stored_mark_is_read_with_the_row_and_closes_the_door()
    {
        await using (var write = TestDatabase.CreateContext())
        {
            await write.Database.ExecuteSqlAsync($"UPDATE owner_account SET own_door_mark = {Mark}");
        }

        await using var context = TestDatabase.CreateContext();
        var owner = await new OwnerAccountRepository(context).FindAsync(CancellationToken.None);

        owner!.OwnDoorMark.ShouldBe(Mark);
        OwnDoor.IsOpen(owner).ShouldBeFalse();
    }
}
