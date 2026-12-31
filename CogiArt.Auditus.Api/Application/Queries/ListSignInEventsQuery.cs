// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Queries;

/// <summary>
/// Lists one page of the sign-in log and the events that matter, the newest first.
/// </summary>
/// <param name="Filter">The page and its size</param>
/// <param name="CurrentSessionId">The session of the request, to mark its rows</param>
public sealed record ListSignInEventsQuery(SignInEventListFilter Filter, Guid CurrentSessionId) : IRequest<SignInEventListResource>;
