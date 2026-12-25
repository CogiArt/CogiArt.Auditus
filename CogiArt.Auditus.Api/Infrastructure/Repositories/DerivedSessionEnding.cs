// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Auditus.Api.Infrastructure.Repositories;

/// <summary>
/// Turns the library's rows of derived sessions into sign-offs inside the caller's transaction, so the app they came from learns that
/// they ended. No foreign key ties these rows to the owner sessions, so removing the owner does not remove them.
/// </summary>
internal static class DerivedSessionEnding
{
    /// <param name="context">The database of the installation</param>
    /// <param name="endedUtc">The moment written as the sign-off</param>
    /// <param name="cancellationToken">Cancels the statement</param>
    public static Task<int> SignOffDerivedSessionsAsync(this AuditusDbContext context, DateTime endedUtc, CancellationToken cancellationToken) =>
        context.Database.ExecuteSqlAsync(
            $"""
            WITH ended AS (DELETE FROM app_sign_in_session RETURNING link_id, attempt_id, kind, protected_reference)
            INSERT INTO app_sign_in_sign_off (id, link_id, attempt_id, kind, protected_reference, created_utc)
            SELECT gen_random_uuid(), link_id, attempt_id, kind, protected_reference, {endedUtc} FROM ended
            """,
            cancellationToken);
}
