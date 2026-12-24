// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Exceptions;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Auditus.Api.Infrastructure.Repositories;

/// <summary>
/// The first step of a change of the access data, inside its transaction: locks the owner row for the rest of the transaction and tells
/// whether the change may be written, which needs the credential version the request read and an active acting session.
/// </summary>
internal static class ActingSessionLock
{
    /// <param name="context">The database of the installation, inside the transaction of the change</param>
    /// <param name="sessionId">The session that asked for the change</param>
    /// <param name="readCredentialVersion">The credential version of the owner row the request read</param>
    /// <param name="nowUtc">The moment of the change</param>
    /// <param name="cancellationToken">Cancels the statements</param>
    /// <returns>False when the owner is gone or the session is not active; the caller then writes nothing</returns>
    /// <exception cref="AccessDataMovedException">The session is active, but the credential version moved</exception>
    public static async Task<bool> LockForActingSessionAsync(
        this AuditusDbContext context, Guid sessionId, long readCredentialVersion, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var storedVersions = await context.Database
            .SqlQueryRaw<long>(OwnerSessionCheckConstraints.OwnerCredentialVersionLockSql, SingleRowIds.OwnerAccount)
            .ToListAsync(cancellationToken);
        if (storedVersions.Count != 1
            || !await context.OwnerSessions.Where(OwnerSession.ActiveAt(nowUtc)).AnyAsync(session => session.Id == sessionId, cancellationToken))
        {
            return false;
        }

        return storedVersions[0] == readCredentialVersion ? true : throw new AccessDataMovedException();
    }
}
