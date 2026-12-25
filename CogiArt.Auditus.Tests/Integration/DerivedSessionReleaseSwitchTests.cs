// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Tests.Architecture;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// The statement of <c>deploy/install-release.sh</c> on the real database: it ends every session that came from another app or an emergency link and no own one, and a database
/// without the table or without one of the columns is no error.
/// </summary>
[TestFixture]
public class DerivedSessionReleaseSwitchTests
{
    private static readonly DateTime Now = new(2026, 12, 24, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime EndedBefore = Now.AddHours(-1);

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        await using var context = TestDatabase.CreateContext();
        context.OwnerAccounts.Add(new OwnerAccount
        {
            Id = SingleRowIds.OwnerAccount, PasswordHash = "release-switch-hash", CreatedUtc = Now, PasswordChangedUtc = Now,
        });
        await context.SaveChangesAsync();
    }

    [TearDown]
    public Task TearDown() => TestDatabase.RemoveOwnerAsync();

    [TestCase(OwnerAuthMethod.House)]
    [TestCase(OwnerAuthMethod.EmergencyLink)]
    public async Task Every_derived_session_ends_and_no_own_one(OwnerAuthMethod method)
    {
        var own = Enum.GetValues<OwnerAuthMethod>().Where(value => value is not (OwnerAuthMethod.House or OwnerAuthMethod.EmergencyLink))
            .Select(NewSession).ToList();
        var derived = NewSession(method);
        var restricted = NewSession(method);
        restricted.RecoveryRestricted = true;
        var ended = NewSession(method);
        ended.RevokedUtc = EndedBefore;
        await using var context = TestDatabase.CreateContext();
        context.OwnerSessions.AddRange([.. own, derived, restricted, ended]);
        await context.SaveChangesAsync();

        await context.Database.ExecuteSqlRawAsync(InstallReleaseScript.DerivedSessionsSql());

        await using var check = TestDatabase.CreateContext();
        var rows = await check.OwnerSessions.AsNoTracking().ToDictionaryAsync(session => session.Id, session => session.RevokedUtc);
        own.ShouldAllBe(session => rows[session.Id] == null);
        rows[derived.Id].ShouldNotBeNull();
        rows[restricted.Id].ShouldNotBeNull();
        rows[ended.Id].ShouldBe(EndedBefore);
    }

    [TestCase("ALTER TABLE owner_session RENAME TO owner_session_away")]
    [TestCase("ALTER TABLE owner_session RENAME COLUMN auth_method TO auth_method_away")]
    [TestCase("ALTER TABLE owner_session RENAME COLUMN revoked_utc TO revoked_utc_away")]
    public async Task A_database_without_the_table_or_a_column_is_no_error(string change)
    {
        await using var context = TestDatabase.CreateContext();
        await using var transaction = await context.Database.BeginTransactionAsync();
        await context.Database.ExecuteSqlRawAsync(change);

        await Should.NotThrowAsync(() => context.Database.ExecuteSqlRawAsync(InstallReleaseScript.DerivedSessionsSql()));

        await transaction.RollbackAsync();
    }

    private static OwnerSession NewSession(OwnerAuthMethod method) => new()
    {
        Id = Guid.NewGuid(),
        OwnerId = SingleRowIds.OwnerAccount,
        TokenHash = OwnerSessionTokens.New().Hash,
        AuthMethod = method,
        CreatedUtc = Now,
        LastSeenUtc = Now,
        AuthenticatedUtc = Now,
        IdleExpiresUtc = Now.AddHours(OwnerSessionDefaults.IdleHours),
        AbsoluteExpiresUtc = Now.AddDays(OwnerSessionDefaults.AbsoluteDays),
        DevicePlatform = DevicePlatform.Windows,
        DeviceBrowser = DeviceBrowser.Edge,
    };
}
