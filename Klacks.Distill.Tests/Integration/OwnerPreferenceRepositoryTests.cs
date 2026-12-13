// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The display preferences of the owner: each save writes only its own column, two racing first saves both land, the database refuses a
/// value outside the lists, and removing the owner removes the preferences.
/// </summary>
[TestFixture]
public class OwnerPreferenceRepositoryTests
{
    private const string OwnerHash = "hash-owner";
    private const string CheckViolation = "23514";
    private const string Dark = "dark";
    private const string Oled = "oled";
    private const string French = "fr";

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

        (await new OwnerPreferenceRepository(context).FindAsync(SingleRowIds.OwnerAccount, CancellationToken.None)).ShouldBeNull();
    }

    [Test]
    public async Task Theme_and_language_are_saved_in_their_own_columns()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await new OwnerPreferenceRepository(context).SaveThemeAsync(SingleRowIds.OwnerAccount, Dark, Created, CancellationToken.None);
        }

        await using (var context = TestDatabase.CreateContext())
        {
            await new OwnerPreferenceRepository(context).SaveUiLanguageAsync(SingleRowIds.OwnerAccount, French, Changed, CancellationToken.None);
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
            new OwnerPreferenceRepository(first).SaveThemeAsync(SingleRowIds.OwnerAccount, Oled, Created, CancellationToken.None),
            new OwnerPreferenceRepository(second).SaveUiLanguageAsync(SingleRowIds.OwnerAccount, French, Created, CancellationToken.None));

        var stored = await ReadAsync();
        stored.ShouldNotBeNull();
        stored.Theme.ShouldBe(Oled);
        stored.UiLanguage.ShouldBe(French);
    }

    [Test]
    public async Task The_database_refuses_a_theme_outside_the_list()
    {
        await using var context = TestDatabase.CreateContext();

        var refusal = await Should.ThrowAsync<DbUpdateException>(
            () => new OwnerPreferenceRepository(context).SaveThemeAsync(SingleRowIds.OwnerAccount, "sepia", Created, CancellationToken.None));

        refusal.InnerException.ShouldBeOfType<PostgresException>().SqlState.ShouldBe(CheckViolation);
    }

    [Test]
    public async Task The_database_refuses_a_language_outside_the_list()
    {
        await using var context = TestDatabase.CreateContext();

        var refusal = await Should.ThrowAsync<DbUpdateException>(
            () => new OwnerPreferenceRepository(context).SaveUiLanguageAsync(SingleRowIds.OwnerAccount, "es", Created, CancellationToken.None));

        refusal.InnerException.ShouldBeOfType<PostgresException>().SqlState.ShouldBe(CheckViolation);
    }

    [Test]
    public async Task Removing_the_owner_removes_the_preferences()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await new OwnerPreferenceRepository(context).SaveThemeAsync(SingleRowIds.OwnerAccount, Dark, Created, CancellationToken.None);
        }

        await TestDatabase.RemoveOwnerAsync();

        (await ReadAsync()).ShouldBeNull();
    }

    private static async Task<OwnerPreference?> ReadAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.OwnerPreferences.AsNoTracking().SingleOrDefaultAsync();
    }
}
