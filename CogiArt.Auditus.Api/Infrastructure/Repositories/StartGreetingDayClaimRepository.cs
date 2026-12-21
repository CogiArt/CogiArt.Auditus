// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Auditus.Api.Infrastructure.Repositories;

/// <summary>
/// Keeps the claim of the day's full start greeting in its single row. The claim is one statement that writes the day only when the row
/// is missing or names another day; the number of written rows tells whether this request got the claim, also when two requests race.
/// Giving it back deletes the row only while it still names that day.
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class StartGreetingDayClaimRepository(AuditusDbContext context) : IStartGreetingDayClaim
{
    public async Task<bool> TryClaimFullAsync(DateOnly day, CancellationToken cancellationToken) =>
        await context.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO start_greeting_day_mark (id, day) VALUES ({SingleRowIds.StartGreetingDayMark}, {day})
            ON CONFLICT (id) DO UPDATE SET day = EXCLUDED.day WHERE start_greeting_day_mark.day <> EXCLUDED.day
            """,
            cancellationToken) == 1;

    public async Task ReleaseFullAsync(DateOnly day) =>
        await context.StartGreetingDayMarks
            .Where(mark => mark.Id == SingleRowIds.StartGreetingDayMark && mark.Day == day)
            .ExecuteDeleteAsync(CancellationToken.None);
}
