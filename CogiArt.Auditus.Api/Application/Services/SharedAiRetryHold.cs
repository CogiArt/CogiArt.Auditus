// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Common.Api.AppLink.SignIn;

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>
/// Remembers in memory that a check of the stored choice led to nothing, so the other app is not asked again for a short while. Kept
/// for one state of the choice: any write gives it a new stamp.
/// </summary>
public sealed class SharedAiRetryHold
{
    private readonly object _sync = new();
    private Guid _stamp;
    private DateTime _sinceUtc;

    public bool IsHeld(Guid stamp, DateTime nowUtc)
    {
        lock (_sync)
        {
            return stamp == _stamp && SignInLimits.IsWithin(_sinceUtc, nowUtc, TimeSpan.FromSeconds(SharedAiLimits.RetryAfterSeconds));
        }
    }

    public void Hold(Guid stamp, DateTime nowUtc)
    {
        lock (_sync)
        {
            _stamp = stamp;
            _sinceUtc = nowUtc;
        }
    }
}
