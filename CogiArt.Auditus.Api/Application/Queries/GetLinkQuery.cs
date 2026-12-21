// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Queries;

/// <summary>
/// Reads a link's state; null when no such link is known.
/// </summary>
/// <param name="LinkId">The link</param>
public sealed record GetLinkQuery(Guid LinkId) : IRequest<LinkStatus?>;
