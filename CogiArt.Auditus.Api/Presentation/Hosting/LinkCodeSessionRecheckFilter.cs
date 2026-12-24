// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Exceptions;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Auditus.Api.Infrastructure.Repositories;
using CogiArt.Auditus.Api.Presentation.Security;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.AppLink.Wire;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace CogiArt.Auditus.Api.Presentation.Hosting;

/// <summary>
/// Around creating a link code (<see cref="AppLinkRoutes.Codes"/>), which the library stores without the lock of the owner row: the
/// credential version is read before, and after the code is stored the asking session and the version are checked again in one
/// transaction that takes that lock first (<see cref="ActingSessionLock"/>), so a change that is written and not yet committed is waited
/// for. When the owner is gone, the session ended or the version moved, the waiting code is voided and the code is not answered: 401
/// without owner or session, else <see cref="AccessDataMovedException"/>.
/// </summary>
public sealed class LinkCodeSessionRecheckFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        if (!IsCodeCreation(http))
        {
            return await next(context);
        }

        var database = http.RequestServices.GetRequiredService<AuditusDbContext>();
        var readVersion = await ReadVersionAsync(database, http.RequestAborted);
        var result = await next(context);
        if (result is not IValueHttpResult { Value: AppLinkCodeCreated })
        {
            return result;
        }

        var sessionId = http.Features.Get<OwnerSessionFeature>()!.Session.Id;
        var now = http.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;
        await using var transaction = await database.Database.BeginTransactionAsync(CancellationToken.None);
        try
        {
            if (await database.LockForActingSessionAsync(sessionId, readVersion, now, CancellationToken.None))
            {
                return result;
            }
        }
        catch (AccessDataMovedException)
        {
            await VoidAsync(database, transaction);
            throw;
        }

        await VoidAsync(database, transaction);
        return Results.Unauthorized();
    }

    private static async Task VoidAsync(AuditusDbContext database, IDbContextTransaction transaction)
    {
        await database.VoidWaitingAppLinkCodesAsync(CancellationToken.None);
        await transaction.CommitAsync(CancellationToken.None);
    }

    private static bool IsCodeCreation(HttpContext http) =>
        HttpMethods.IsPost(http.Request.Method)
        && http.GetEndpoint() is RouteEndpoint endpoint
        && endpoint.RoutePattern.RawText?.EndsWith(AppLinkRoutes.Codes, StringComparison.Ordinal) == true;

    private static Task<long> ReadVersionAsync(AuditusDbContext database, CancellationToken cancellationToken) =>
        database.OwnerAccounts.AsNoTracking()
            .Where(owner => owner.Id == SingleRowIds.OwnerAccount)
            .Select(owner => owner.CredentialVersion)
            .FirstOrDefaultAsync(cancellationToken);
}
