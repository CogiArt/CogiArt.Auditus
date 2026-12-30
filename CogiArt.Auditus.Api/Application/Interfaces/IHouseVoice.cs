// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Application.Interfaces;

public interface IHouseVoice
{
    /// <summary>The voice chosen in the shared settings while it applies here, or null while the own voice applies. Calls nothing out.</summary>
    Task<string?> CurrentAsync(CancellationToken cancellationToken);

    /// <summary>Asks the other app for the voice. True when nothing is held because it could not be reached, so it is asked again soon.</summary>
    Task<bool> RefreshAsync(CancellationToken cancellationToken);
}
