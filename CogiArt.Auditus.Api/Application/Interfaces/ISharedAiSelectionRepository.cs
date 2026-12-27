// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Api.Application.Interfaces;

public interface ISharedAiSelectionRepository
{
    /// <summary>The choice as stored now, untracked; null while the own providers are used.</summary>
    Task<SharedAiSelection?> FindAsync(CancellationToken cancellationToken);

    /// <summary>Stores the choice in place of any earlier one.</summary>
    Task ReplaceAsync(SharedAiSelection selection, CancellationToken cancellationToken);

    /// <returns>False when the choice was changed or removed since it was read</returns>
    Task<bool> TryUpdateAsync(SharedAiSelection selection, CancellationToken cancellationToken);

    /// <returns>False when there was no choice</returns>
    Task<bool> RemoveAsync(CancellationToken cancellationToken);
}
