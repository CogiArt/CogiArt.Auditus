// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Api.Application.Interfaces;

public interface IHouseAiReader
{
    /// <summary>The id of the link to the other app, or null when there is none that counts. Calls nothing out.</summary>
    Task<Guid?> PairedLinkIdAsync(CancellationToken cancellationToken);

    /// <summary>Asks the other app for its AI providers over the existing link. Stores nothing.</summary>
    Task<HouseAiRead> ReadAsync(CancellationToken cancellationToken);
}
