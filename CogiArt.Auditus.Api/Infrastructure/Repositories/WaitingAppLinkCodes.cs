// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Auditus.Api.Infrastructure.Repositories;

/// <summary>
/// Voids the link codes that wait for an app, when the owner ends other sessions (sign out everywhere, password change): a code made
/// by a session that must end would still hand out the provider keys. Connected apps stay; the owner disconnects them by name.
/// </summary>
internal static class WaitingAppLinkCodes
{
    /// <param name="context">The database of the installation</param>
    /// <param name="cancellationToken">Cancels the statement</param>
    public static Task<int> VoidWaitingAppLinkCodesAsync(this AuditusDbContext context, CancellationToken cancellationToken) =>
        context.Set<AppLinkClient>().Where(link => link.State == AppLinkClientState.Waiting).ExecuteDeleteAsync(cancellationToken);
}
