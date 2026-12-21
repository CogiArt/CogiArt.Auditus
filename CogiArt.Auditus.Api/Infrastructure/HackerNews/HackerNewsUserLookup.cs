// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Network;

namespace CogiArt.Auditus.Api.Infrastructure.HackerNews;

/// <summary>
/// Checks a Hacker News user name with one user request of the read-only client: a readable user is Found, a user the API does not
/// know (it answers null, also for an account without any comment or story) is NotFound, anything else is Unavailable.
/// </summary>
/// <param name="client">The read-only Hacker News client</param>
public sealed class HackerNewsUserLookup(HackerNewsApiClient client) : IHackerNewsUserLookup
{
    public async Task<HackerNewsUserCheckKind> CheckAsync(Guid accountId, string userName, CancellationToken cancellationToken) =>
        (await client.GetUserAsync(accountId, userName, cancellationToken)).Kind switch
        {
            NetworkCallKind.Ok => HackerNewsUserCheckKind.Found,
            NetworkCallKind.Gone => HackerNewsUserCheckKind.NotFound,
            _ => HackerNewsUserCheckKind.Unavailable,
        };
}
