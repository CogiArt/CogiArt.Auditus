// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Exceptions;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Auditus.Api.Infrastructure.Repositories;
using CogiArt.Auditus.Api.Presentation.Security;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.AppLink.Wire;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Auditus.Api.Presentation.Hosting;

/// <summary>
/// Around creating a link code (<see cref="AppLinkRoutes.Codes"/>), which the library stores without the lock of the owner row: the
/// credential version is read before, and after the code is stored the asking session and the version are read again from the database.
/// When the session ended or the version moved in between, the waiting code is voided and the code is not answered: 401 for an ended
/// session, else <see cref="AccessDataMovedException"/>. No lock is needed: a later sign-out and changes of the access data delete the
/// waiting code themselves.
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
        var active = await database.OwnerSessions.Where(OwnerSession.ActiveAt(now))
            .AnyAsync(session => session.Id == sessionId, CancellationToken.None);
        if (active && await ReadVersionAsync(database, CancellationToken.None) == readVersion)
        {
            return result;
        }

        await database.VoidWaitingAppLinkCodesAsync(CancellationToken.None);
        return active ? throw new AccessDataMovedException() : Results.Unauthorized();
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
