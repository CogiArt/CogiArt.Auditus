// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Queries;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Answers the overview of the channel setup guide.
/// </summary>
/// <param name="overview">Builds the overview</param>
public sealed class GetChannelSetupQueryHandler(IChannelSetupOverviewReader overview)
    : IRequestHandler<GetChannelSetupQuery, ChannelSetupOverview>
{
    public Task<ChannelSetupOverview> Handle(GetChannelSetupQuery request, CancellationToken cancellationToken) =>
        overview.ReadAsync(cancellationToken);
}
