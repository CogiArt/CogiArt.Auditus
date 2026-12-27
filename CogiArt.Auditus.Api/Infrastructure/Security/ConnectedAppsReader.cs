// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Auditus.Api.Application.Interfaces;

namespace CogiArt.Auditus.Api.Infrastructure.Security;

/// <summary>Reads whether an app is connected to this one.</summary>
/// <param name="source">This app's own source side</param>
public sealed class ConnectedAppsReader(AppLinkSourceService source) : IConnectedAppsReader
{
    public async Task<bool> AnyAsync(CancellationToken cancellationToken) =>
        (await source.ListAsync(cancellationToken)).Clients.Any(app => app.State == AppLinkClientState.Active);
}
