// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Auditus.Api.Infrastructure.Persistence;

/// <summary>
/// How a database that may come from a backup is read. The moment of its state is the newest row of the sign-in log, never later than
/// now: that row is never newer than the backup as long as the service has not run since the restore. A passkey counts as waiting when
/// its wait ended after that moment, so no passkey that waited when the backup was made is missed. Read the moment before the caller
/// writes a row of its own. The rows of the library's notices (<see cref="SignInNoticeRows"/>) are not read for the moment: a command
/// of the server can write one before the service runs.
/// </summary>
internal static class RestoredState
{
    /// <param name="context">The database of the installation</param>
    /// <param name="nowUtc">The moment of the run</param>
    /// <param name="cancellationToken">Cancels the query</param>
    public static async Task<DateTime> ReadStateUtcAsync(this AuditusDbContext context, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var noticeKinds = SignInNoticeRows.Kinds.ToList();
        var newest = await context.SignInEvents
            .Where(row => !noticeKinds.Contains(row.Kind))
            .MaxAsync(row => (DateTime?)row.OccurredUtc, cancellationToken);
        return newest is { } value && value < nowUtc ? value : nowUtc;
    }

    /// <param name="context">The database of the installation</param>
    /// <param name="stateUtc">The moment of the state (<see cref="ReadStateUtcAsync"/>)</param>
    public static IQueryable<OwnerPasskey> PasskeysWaitingAt(this AuditusDbContext context, DateTime stateUtc) =>
        context.OwnerPasskeys.Where(passkey => passkey.UntrustedUntilUtc != null && passkey.UntrustedUntilUtc > stateUtc);
}
