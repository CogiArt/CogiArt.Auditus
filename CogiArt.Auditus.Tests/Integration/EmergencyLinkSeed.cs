// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.SignIn.Emergency;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>Emergency links of the shared sign-in, for the changes that have to end them.</summary>
internal static class EmergencyLinkSeed
{
    private const int LinkCount = 2;

    /// <summary>Stores a link that still waits for its use and one whose session is open.</summary>
    /// <param name="createdUtc">The moment both were made</param>
    internal static async Task SeedAsync(DateTime createdUtc)
    {
        await using var context = TestDatabase.CreateContext();
        context.AddRange(
            new EmergencyLink
            {
                Id = Guid.NewGuid(), ValueHash = "waiting-link-hash", CreatedUtc = createdUtc, ExpiresUtc = createdUtc.AddMinutes(10),
            },
            new EmergencyLink
            {
                Id = Guid.NewGuid(), ValueHash = "used-link-hash", CreatedUtc = createdUtc, ExpiresUtc = createdUtc.AddMinutes(10),
                UsedUtc = createdUtc, SessionId = Guid.NewGuid(),
            });
        await context.SaveChangesAsync();
    }

    /// <summary>Both rows stay, because a used one is the owner's notice, and neither holds any more.</summary>
    /// <param name="endedUtc">The moment written as the end</param>
    internal static async Task ShouldAllBeEndedAsync(DateTime endedUtc)
    {
        await using var context = TestDatabase.CreateContext();
        (await context.Set<EmergencyLink>().AsNoTracking().Select(link => link.InvalidatedUtc).ToListAsync())
            .ShouldBe(Enumerable.Repeat((DateTime?)endedUtc, LinkCount));
    }
}
