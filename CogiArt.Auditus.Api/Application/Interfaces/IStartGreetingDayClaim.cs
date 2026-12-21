// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Application.Interfaces;

/// <summary>
/// The claim of the full start greeting of an installation day, kept across restarts of Auditus: it is given once per day and
/// atomically, so two tabs asking at the same moment cannot both get it, and it can be given back when the request ended without a
/// greeting.
/// </summary>
public interface IStartGreetingDayClaim
{
    /// <summary>
    /// Takes the claim of <paramref name="day"/>; false when it was already taken for that day.
    /// </summary>
    Task<bool> TryClaimFullAsync(DateOnly day, CancellationToken cancellationToken);

    /// <summary>
    /// Gives the claim of <paramref name="day"/> back, so the next request can still get the full greeting; a claim of another day stays.
    /// Not cancellable: it runs after the client went away.
    /// </summary>
    Task ReleaseFullAsync(DateOnly day);
}
