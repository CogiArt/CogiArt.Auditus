// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// What the database keeps on a move of the sign-in: a known mark never stands without its number, an unknown one may, and a used number
/// stays when the owner row goes.
/// </summary>
[TestFixture]
public class OwnerMoveSchemaTests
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
            Id = SingleRowIds.OwnerAccount, PasswordHash = "move-schema-hash", CreatedUtc = Now, PasswordChangedUtc = Now,
        });
        await context.SaveChangesAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        await TestDatabase.RemoveOwnerAsync();
        await TestDatabase.ResetAsync();
    }

    [TestCase(OwnDoorMarks.MoveRunning)]
    [TestCase(OwnDoorMarks.AtHouse)]
    public async Task A_known_mark_needs_its_number(string mark)
    {
        await using var context = TestDatabase.CreateContext();

        var refused = await Should.ThrowAsync<PostgresException>(
            () => context.Database.ExecuteSqlAsync($"UPDATE owner_account SET own_door_mark = {mark}"));

        refused.ConstraintName.ShouldBe(OwnerMoveTables.OwnerMoveNumberName);
        (await context.Database.ExecuteSqlAsync($"UPDATE owner_account SET own_door_mark = {mark}, move_number = {Guid.NewGuid()}")).ShouldBe(1);
    }

    [Test]
    public async Task An_unknown_mark_may_stand_without_a_number()
    {
        await using var context = TestDatabase.CreateContext();

        (await context.Database.ExecuteSqlRawAsync("UPDATE owner_account SET own_door_mark = 'a value of a later version'")).ShouldBe(1);
    }

    [Test]
    public async Task A_used_number_outlives_the_owner_row()
    {
        var number = Guid.NewGuid();
        await using (var context = TestDatabase.CreateContext())
        {
            context.OwnerMovesUsed.Add(new OwnerMoveUsed { Number = number, UsedUtc = Now, Reason = OwnerMoveEnd.MovedBack });
            await context.SaveChangesAsync();
        }

        await TestDatabase.RemoveOwnerAsync();

        await using var check = TestDatabase.CreateContext();
        var used = await check.OwnerMovesUsed.SingleAsync();
        (used.Number, used.Reason).ShouldBe((number, OwnerMoveEnd.MovedBack));
    }
}
