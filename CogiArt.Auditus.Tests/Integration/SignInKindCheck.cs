// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>Changes the check of the kinds of the sign-in log in the test database for one test and puts it back.</summary>
internal static class SignInKindCheck
{
    /// <param name="condition">The SQL condition the check keeps from now on</param>
    internal static async Task ReplaceAsync(string condition)
    {
        await using var context = TestDatabase.CreateContext();
        var table = SignInSecurityTables.EventTable;
        var name = SignInSecurityTables.EventKindName;
        var sql = $"ALTER TABLE {table} DROP CONSTRAINT {name}, ADD CONSTRAINT {name} CHECK ({condition})";
        await context.Database.ExecuteSqlRawAsync(sql);
    }

    /// <summary>Empties the tables, so no row of the test is in the way, and puts the check of the model back.</summary>
    internal static async Task RestoreAsync()
    {
        await TestDatabase.ResetAsync();
        await ReplaceAsync(SignInSecurityTables.EventKind);
    }
}
