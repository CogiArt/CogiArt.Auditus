// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// The claim of the day's full start greeting in memory, with the same rules as the database row: once per day, given back only for
/// the day it names. With <see cref="ReleaseFails"/> giving back throws, like a database that is gone.
/// </summary>
internal sealed class InMemoryStartGreetingDayClaim : IStartGreetingDayClaim
{
    private readonly object _gate = new();
    private DateOnly? _day;

    public bool ReleaseFails { get; set; }

    public Task<bool> TryClaimFullAsync(DateOnly day, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_day == day)
            {
                return Task.FromResult(false);
            }

            _day = day;
            return Task.FromResult(true);
        }
    }

    public Task ReleaseFullAsync(DateOnly day)
    {
        if (ReleaseFails)
        {
            throw new InvalidOperationException(nameof(ReleaseFails));
        }

        lock (_gate)
        {
            if (_day == day)
            {
                _day = null;
            }
        }

        return Task.CompletedTask;
    }
}
