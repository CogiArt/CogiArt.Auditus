// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Api.Infrastructure.Persistence;

/// <summary>
/// Moves the sign-in to another app and back; no step is written yet.
/// </summary>
/// <param name="context">The database of the installation</param>
public sealed class OwnerMove(AuditusDbContext context) : IOwnerMove
{
    public Task<OwnerMoveState> ReadStateAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task<bool> IsUsedAsync(Guid number, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task<OwnerMoveBeginning> BeginAsync(OwnerMoveConditions conditions, DateTime nowUtc, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<bool> CommitAsync(Guid number, MoveMarker marker, DateTime nowUtc, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<bool> CatchUpAsync(Guid number, DateTime nowUtc, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task<bool> AbortAsync(Guid number, bool markerPresent, DateTime nowUtc, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<OwnerMoveBack> TakeBackAsync(
        MoveMarker marker, Func<bool> deleteSetupCode, DateTime nowUtc, CancellationToken cancellationToken) => throw new NotSupportedException();
}
