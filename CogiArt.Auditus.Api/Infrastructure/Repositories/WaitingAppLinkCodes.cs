// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Auditus.Api.Infrastructure.Repositories;

/// <summary>
/// Voids the codes that wait to be used, the link codes for an app and the pairing code for the browser extension, whenever a session
/// is ended by the owner or the credential version is raised. Connected apps and paired extensions stay; the owner disconnects them by
/// name.
/// </summary>
internal static class WaitingAppLinkCodes
{
    /// <param name="context">The database of the installation</param>
    /// <param name="cancellationToken">Cancels the statement</param>
    /// <returns>The number of link codes voided</returns>
    public static async Task<int> VoidWaitingAppLinkCodesAsync(this AuditusDbContext context, CancellationToken cancellationToken)
    {
        await context.VoidWaitingPairingCodeAsync(DateTime.UtcNow, cancellationToken);
        return await context.Set<AppLinkClient>()
            .Where(link => link.State == AppLinkClientState.Waiting)
            .ExecuteDeleteAsync(cancellationToken);
    }

    /// <param name="context">The database of the installation</param>
    /// <param name="nowUtc">The time of the change</param>
    /// <param name="cancellationToken">Cancels the statement</param>
    /// <returns>The number of pairing codes voided</returns>
    public static Task<int> VoidWaitingPairingCodeAsync(
        this AuditusDbContext context, DateTime nowUtc, CancellationToken cancellationToken) =>
        context.ChannelVaults
            .Where(vault => vault.PairingCodeHash != null)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(vault => vault.PairingCodeHash, (string?)null)
                    .SetProperty(vault => vault.PairingCodeExpiresUtc, (DateTime?)null)
                    .SetProperty(vault => vault.PairingCodeFailures, 0)
                    .SetProperty(vault => vault.UpdatedUtc, nowUtc),
                cancellationToken);
}
