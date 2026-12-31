// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Queries;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Reads one page of the sign-in log and the events that matter for the owner and marks the rows of the asking session. The
/// session ids stay in the repository.
/// </summary>
/// <param name="events">Reads the log</param>
public sealed class ListSignInEventsQueryHandler(ISignInEventRepository events)
    : IRequestHandler<ListSignInEventsQuery, SignInEventListResource>
{
    public async Task<SignInEventListResource> Handle(ListSignInEventsQuery request, CancellationToken cancellationToken)
    {
        var page = await events.ListAsync(request.Filter.Page, request.Filter.PageSize, cancellationToken);
        var important = await events.ListImportantAsync(SignInEventDefaults.MaxImportantShown, cancellationToken);
        return new SignInEventListResource(
            Resources(page.Items, request.CurrentSessionId),
            page.TotalCount,
            page.Page,
            page.PageSize,
            Resources(important, request.CurrentSessionId));
    }

    private static List<SignInEventResource> Resources(IEnumerable<SignInEvent> entries, Guid currentSessionId) =>
        entries
            .Select(entry => new SignInEventResource(
                entry.OccurredUtc,
                entry.Kind,
                entry.Outcome,
                entry.Method,
                entry.Ip,
                entry.DevicePlatform,
                entry.DeviceBrowser,
                entry.SessionId == currentSessionId))
            .ToList();
}
