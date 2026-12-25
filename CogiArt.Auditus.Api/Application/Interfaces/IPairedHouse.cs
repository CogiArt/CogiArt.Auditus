// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Application.Interfaces;

/// <summary>The app on this server that signs the owner in.</summary>
public interface IPairedHouse
{
    /// <summary>Asks that app now; stores and ends nothing.</summary>
    /// <returns>True only while root connected both on this server and that app confirms that the connection signs the owner in</returns>
    Task<bool> ConfirmsAsync(CancellationToken cancellationToken);
}
