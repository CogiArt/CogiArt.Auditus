// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// Sets the mark of the own door together with the number of the move on the stored owner row, as the database rule asks for.
/// </summary>
internal static class OwnerMoveMark
{
    /// <param name="mark">The mark; null opens the door</param>
    /// <param name="number">The number of the move; null for a mark without one</param>
    internal static async Task SetAsync(string? mark, Guid? number)
    {
        await using var context = TestDatabase.CreateContext();
        (await context.OwnerAccounts.ExecuteUpdateAsync(setters => setters
            .SetProperty(owner => owner.OwnDoorMark, mark)
            .SetProperty(owner => owner.MoveNumber, number))).ShouldBe(1);
    }
}
