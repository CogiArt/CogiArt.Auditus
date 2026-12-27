// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Auditus.Api.Infrastructure.Persistence;

/// <summary>Ends what a stored choice can do when the data goes to another state: the key goes, the choice stays and is paused.</summary>
public static class SharedAiPauseExtensions
{
    public static Task<int> PauseSharedAiAsync(this AuditusDbContext context, CancellationToken cancellationToken) =>
        context.Set<SharedAiSelection>().ExecuteUpdateAsync(
            setters => setters
                .SetProperty(choice => choice.ProtectedApiKey, (string?)null)
                .SetProperty(choice => choice.Pause, SharedAiPause.NotPaired)
                .SetProperty(choice => choice.Stamp, Guid.NewGuid()),
            cancellationToken);
}
