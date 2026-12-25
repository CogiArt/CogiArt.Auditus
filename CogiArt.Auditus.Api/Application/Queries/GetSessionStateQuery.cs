// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Queries;

/// <summary>
/// Asks for the session state of the sign-in page.
/// </summary>
/// <param name="IsAuthenticated">True when the request carries a session cookie that passed validation</param>
/// <param name="IsDerivedSession">True when that session came from a sign-in at another app</param>
/// <param name="SignedInVia">The origin of that session when the pages have to know it (<c>SessionOrigins</c>)</param>
public sealed record GetSessionStateQuery(bool IsAuthenticated, bool IsDerivedSession = false, string? SignedInVia = null)
    : IRequest<SessionStateResponse>;
