// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Auditus.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// The start of <c>owner_account.credential_version</c> on the real database: every new row draws its own random number, also one
/// inserted without naming the column, the insert of the setup hands the drawn number back, and migration OwnerCredentialVersion gives
/// an existing row one. A program version without the column names its other columns only, so it can still set up an owner.
/// </summary>
[TestFixture]
public class OwnerCredentialVersionTests
{
    private const string MigrationBeforeCredentialVersion = "20261224020553_SpeechPause";
    private const string Hash = "credential-version-hash";
    private const long SmallestPlausibleStart = 1;
    private const long LargestStart = (1L << 48) + 1;

    private static readonly DateTime Now = new(2026, 12, 24, 8, 0, 0, DateTimeKind.Utc);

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

        await TestDatabase.RemoveOwnerAsync();
    }

    [Test]
    public async Task Two_new_rows_start_at_different_random_numbers()
    {
        await InsertWithoutVersionAsync();
        var first = await ReadAsync();
        await TestDatabase.RemoveOwnerAsync();
        await InsertWithoutVersionAsync();
        var second = await ReadAsync();

        first.ShouldBeGreaterThan(SmallestPlausibleStart);
        second.ShouldBeGreaterThan(SmallestPlausibleStart);
        second.ShouldNotBe(first);
        first.ShouldBeLessThanOrEqualTo(LargestStart);
        second.ShouldBeLessThanOrEqualTo(LargestStart);
    }

    [Test]
    public async Task A_first_setup_that_names_every_column_but_this_one_is_accepted()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await context.Database.ExecuteSqlAsync(
                $"INSERT INTO owner_account (id, password_hash, created_utc, password_changed_utc, protected_totp_secret, totp_last_step, totp_enrolled_utc) VALUES ({SingleRowIds.OwnerAccount}, {Hash}, {Now}, {Now}, {"protected-secret"}, {1L}, {Now})");
        }

        (await ReadAsync()).ShouldBeGreaterThan(SmallestPlausibleStart);
    }

    [Test]
    public async Task The_insert_of_an_owner_hands_back_the_drawn_number()
    {
        var owner = new OwnerAccount
        {
            Id = SingleRowIds.OwnerAccount, PasswordHash = Hash, CreatedUtc = Now, PasswordChangedUtc = Now,
        };
        await using (var context = TestDatabase.CreateContext())
        {
            (await new OwnerAccountRepository(context).TryAddAsync(owner, CancellationToken.None)).ShouldBeTrue();
        }

        owner.CredentialVersion.ShouldBeGreaterThan(SmallestPlausibleStart);
        owner.CredentialVersion.ShouldBe(await ReadAsync());
    }

    [Test]
    public async Task The_migration_gives_an_existing_row_a_random_number()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeCredentialVersion);
        }

        await InsertWithoutVersionAsync();
        await using (var context = TestDatabase.CreateContext())
        {
            await context.GetService<IMigrator>().MigrateAsync();
        }

        (await ReadAsync()).ShouldBeGreaterThan(SmallestPlausibleStart);
    }

    private static async Task InsertWithoutVersionAsync()
    {
        await using var context = TestDatabase.CreateContext();
        await context.Database.ExecuteSqlAsync(
            $"INSERT INTO owner_account (id, password_hash, created_utc, password_changed_utc) VALUES ({SingleRowIds.OwnerAccount}, {Hash}, {Now}, {Now})");
    }

    private static async Task<long> ReadAsync()
    {
        await using AuditusDbContext context = TestDatabase.CreateContext();
        return (await context.OwnerAccounts.AsNoTracking().SingleAsync()).CredentialVersion;
    }
}
