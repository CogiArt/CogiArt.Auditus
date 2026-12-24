// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// What a change of the access data acts with: an active session of the stored owner and the credential version the request read.
/// </summary>
internal static class ActingSession
{
    internal static async Task<Guid> SeedAsync(DateTime nowUtc)
    {
        var session = new OwnerSession
        {
            Id = Guid.NewGuid(),
            OwnerId = SingleRowIds.OwnerAccount,
            TokenHash = OwnerSessionTokens.New().Hash,
            AuthMethod = OwnerAuthMethod.Password,
            CreatedUtc = nowUtc,
            LastSeenUtc = nowUtc,
            AuthenticatedUtc = nowUtc,
            IdleExpiresUtc = nowUtc.AddHours(OwnerSessionDefaults.IdleHours),
            AbsoluteExpiresUtc = nowUtc.AddDays(OwnerSessionDefaults.AbsoluteDays),
            DevicePlatform = DevicePlatform.Windows,
            DeviceBrowser = DeviceBrowser.Edge,
        };
        await using var context = TestDatabase.CreateContext();
        context.OwnerSessions.Add(session);
        await context.SaveChangesAsync();
        return session.Id;
    }

    internal static async Task<long> VersionAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.OwnerAccounts.Select(owner => owner.CredentialVersion).SingleAsync();
    }
}
