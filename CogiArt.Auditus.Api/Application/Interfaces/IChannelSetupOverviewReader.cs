// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;

namespace CogiArt.Auditus.Api.Application.Interfaces;

public interface IChannelSetupOverviewReader
{
    Task<ChannelSetupOverview> ReadAsync(CancellationToken cancellationToken);
}
