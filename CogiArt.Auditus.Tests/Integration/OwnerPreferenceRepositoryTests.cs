// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Preferences;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Auditus.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// The display preferences of the owner, stored by the CogiArt.Common repository in Auditus' table and against Auditus' real schema
/// (check constraints, the foreign key to the owner): each save writes only its own column, two racing first saves both land, the database refuses a
/// value outside the lists, and removing the owner removes the preferences. Racing first saves (the first sign-in sends theme and
/// language at once) log no error: the save is one atomic upsert, not an insert that fails and is repeated.
/// </summary>
[TestFixture]
public class OwnerPreferenceRepositoryTests
{
    private const string OwnerHash = "hash-owner";
    private const string CheckViolation = "23514";
    private const string Dark = "dark";
    private const string Oled = "oled";
    private const string French = "fr";
    private const int RaceRounds = 20;

    private static readonly DateTime Created = new(2026, 12, 13, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Changed = new(2026, 12, 13, 9, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.RemoveOwnerAsync();
        await using var context = TestDatabase.CreateContext();
        context.OwnerAccounts.Add(new OwnerAccount
        {
            Id = SingleRowIds.OwnerAccount, PasswordHash = OwnerHash, CreatedUtc = Created, PasswordChangedUtc = Created,
        });
        await context.SaveChangesAsync();
    }

    [TearDown]
    public Task TearDown() => TestDatabase.RemoveOwnerAsync();

    [Test]
    public async Task Nothing_is_found_before_the_first_save()
    {
        await using var context = TestDatabase.CreateContext();

        (await new OwnerPreferenceRepository<AuditusDbContext>(context).FindAsync(SingleRowIds.OwnerAccount, CancellationToken.None)).ShouldBeNull();
    }

    [Test]
    public async Task Theme_and_language_are_saved_in_their_own_columns()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await new OwnerPreferenceRepository<AuditusDbContext>(context).SaveThemeAsync(SingleRowIds.OwnerAccount, Dark, Created, CancellationToken.None);
        }

        await using (var context = TestDatabase.CreateContext())
        {
            await new OwnerPreferenceRepository<AuditusDbContext>(context).SaveUiLanguageAsync(SingleRowIds.OwnerAccount, French, Changed, CancellationToken.None);
        }

        var stored = await ReadAsync();
        stored.ShouldNotBeNull();
        stored.Theme.ShouldBe(Dark);
        stored.UiLanguage.ShouldBe(French);
        stored.UpdatedUtc.ShouldBe(Changed);
    }

    [Test]
    public async Task Two_racing_first_saves_both_land()
    {
        await using var first = TestDatabase.CreateContext();
        await using var second = TestDatabase.CreateContext();

        await Task.WhenAll(
            new OwnerPreferenceRepository<AuditusDbContext>(first).SaveThemeAsync(SingleRowIds.OwnerAccount, Oled, Created, CancellationToken.None),
            new OwnerPreferenceRepository<AuditusDbContext>(second).SaveUiLanguageAsync(SingleRowIds.OwnerAccount, French, Created, CancellationToken.None));

        var stored = await ReadAsync();
        stored.ShouldNotBeNull();
        stored.Theme.ShouldBe(Oled);
        stored.UiLanguage.ShouldBe(French);
    }

    [Test]
    public async Task Racing_first_saves_of_theme_and_language_log_no_error_and_keep_both_values()
    {
        var capture = new LogCapture();
        using var loggers = LoggerFactory.Create(builder => builder.AddProvider(new CapturingLoggerProvider(capture)));

        for (var round = 0; round < RaceRounds; round++)
        {
            await using (var cleanup = TestDatabase.CreateContext())
            {
                await cleanup.OwnerPreferences.ExecuteDeleteAsync();
            }

            await using var first = LoggingContext(loggers);
            await using var second = LoggingContext(loggers);

            await Task.WhenAll(
                new OwnerPreferenceRepository<AuditusDbContext>(first).SaveThemeAsync(SingleRowIds.OwnerAccount, Oled, Created, CancellationToken.None),
                new OwnerPreferenceRepository<AuditusDbContext>(second).SaveUiLanguageAsync(SingleRowIds.OwnerAccount, French, Created, CancellationToken.None));

            var stored = await ReadAsync();
            stored.ShouldNotBeNull();
            stored.Theme.ShouldBe(Oled);
            stored.UiLanguage.ShouldBe(French);
        }

        capture.ErrorCount.ShouldBe(0);
    }

    [Test]
    public async Task The_database_refuses_a_theme_outside_the_list()
    {
        await using var context = TestDatabase.CreateContext();

        var refusal = await Should.ThrowAsync<PostgresException>(
            () => new OwnerPreferenceRepository<AuditusDbContext>(context).SaveThemeAsync(SingleRowIds.OwnerAccount, "sepia", Created, CancellationToken.None));

        refusal.SqlState.ShouldBe(CheckViolation);
    }

    [Test]
    public async Task The_database_refuses_a_language_outside_the_list()
    {
        await using var context = TestDatabase.CreateContext();

        var refusal = await Should.ThrowAsync<PostgresException>(
            () => new OwnerPreferenceRepository<AuditusDbContext>(context).SaveUiLanguageAsync(SingleRowIds.OwnerAccount, "es", Created, CancellationToken.None));

        refusal.SqlState.ShouldBe(CheckViolation);
    }

    [Test]
    public async Task Removing_the_owner_removes_the_preferences()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await new OwnerPreferenceRepository<AuditusDbContext>(context).SaveThemeAsync(SingleRowIds.OwnerAccount, Dark, Created, CancellationToken.None);
        }

        await TestDatabase.RemoveOwnerAsync();

        (await ReadAsync()).ShouldBeNull();
    }

    private static AuditusDbContext LoggingContext(ILoggerFactory loggers) =>
        new(TestDatabase.CreateOptionsBuilder().UseLoggerFactory(loggers).Options);

    private static async Task<OwnerPreference?> ReadAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.OwnerPreferences.AsNoTracking().SingleOrDefaultAsync();
    }
}
