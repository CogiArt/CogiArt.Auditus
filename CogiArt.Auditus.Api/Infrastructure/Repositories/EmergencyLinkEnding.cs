// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Common.Api.AppLink.SignIn.Emergency;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Auditus.Api.Infrastructure.Repositories;

/// <summary>
/// Ends the emergency links of the shared sign-in inside the caller's transaction, as the library's own "end all" does: a waiting link
/// opens nothing any more, and the session of a used one no longer holds. The rows stay, because a used one is the owner's notice.
/// </summary>
internal static class EmergencyLinkEnding
{
    /// <param name="context">The database of the installation</param>
    /// <param name="endedUtc">The moment written as the end</param>
    /// <param name="cancellationToken">Cancels the statement</param>
    public static Task<int> EndEmergencyLinksAsync(this AuditusDbContext context, DateTime endedUtc, CancellationToken cancellationToken) =>
        context.Set<EmergencyLink>()
            .Where(link => link.InvalidatedUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(link => link.InvalidatedUtc, endedUtc), cancellationToken);
}
