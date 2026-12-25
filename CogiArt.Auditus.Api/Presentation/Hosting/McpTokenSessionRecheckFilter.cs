// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Exceptions;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Auditus.Api.Presentation.Security;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CogiArt.Auditus.Api.Presentation.Hosting;

/// <summary>
/// Around creating an access token, which the library stores without looking at the session again: the credential version is read
/// before, and after the token is stored the asking session and the version are read again from the database. When the session ended
/// or the version moved in between, exactly that token is deleted and not answered: 401 for an ended session, else
/// <see cref="AccessDataMovedException"/>. No lock is needed here: the token row refers to the owner row, and every change of the access
/// data locks that row FOR UPDATE before it writes. A token stored while such a change is open therefore waits for its commit, so this
/// second read sees it; after a reset that removed the owner the token cannot be stored at all, which answers 401; a token stored earlier is like every other token the change finds, and a reset deletes it.
/// </summary>
public sealed class McpTokenSessionRecheckFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        var database = http.RequestServices.GetRequiredService<AuditusDbContext>();
        var readVersion = await ReadVersionAsync(database, http.RequestAborted);
        object? result;
        try
        {
            result = await next(context);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation })
        {
            return Results.Unauthorized();
        }

        if (result is not IValueHttpResult { Value: McpTokenCreated created })
        {
            return result;
        }

        var sessionId = http.Features.Get<OwnerSessionFeature>()!.Session.Id;
        var now = http.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;
        var active = await database.OwnerSessions.Where(OwnerSession.ActiveAt(now))
            .AnyAsync(session => session.Id == sessionId, CancellationToken.None);
        if (active && await ReadVersionAsync(database, CancellationToken.None) == readVersion)
        {
            return result;
        }

        await database.Set<McpAccessToken>().Where(token => token.Id == created.Id).ExecuteDeleteAsync(CancellationToken.None);
        return active ? throw new AccessDataMovedException() : Results.Unauthorized();
    }

    private static Task<long> ReadVersionAsync(AuditusDbContext database, CancellationToken cancellationToken) =>
        database.OwnerAccounts.AsNoTracking()
            .Where(owner => owner.Id == SingleRowIds.OwnerAccount)
            .Select(owner => owner.CredentialVersion)
            .FirstOrDefaultAsync(cancellationToken);
}
