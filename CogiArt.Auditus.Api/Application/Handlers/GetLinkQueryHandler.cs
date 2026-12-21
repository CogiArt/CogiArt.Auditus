// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Queries;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Reads a link's state through <see cref="LinkedDeviceLinking"/>.
/// </summary>
/// <param name="linking">The link flow</param>
public sealed class GetLinkQueryHandler(LinkedDeviceLinking linking) : IRequestHandler<GetLinkQuery, LinkStatus?>
{
    public Task<LinkStatus?> Handle(GetLinkQuery request, CancellationToken cancellationToken) => linking.GetAsync(request.LinkId);
}
