// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Application.Interfaces;

/// <summary>Kept apart from <see cref="IHouseAiReader"/>: the model resolution must not depend on this app's source side.</summary>
public interface IConnectedAppsReader
{
    /// <summary>True when another app is connected to this one and takes its AI providers from here.</summary>
    Task<bool> AnyAsync(CancellationToken cancellationToken);
}
