// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Counts the model calls of the start greeting for the installation day (registered as a singleton, kept in memory). After a restart
/// of Auditus the count starts again; the full greeting, and with it the model, still comes only once a day, because its claim is kept
/// in the database (<see cref="Interfaces.IStartGreetingDayClaim"/>). A new day starts the count again.
/// </summary>

namespace CogiArt.Auditus.Api.Application.Assistant.Greeting;

public sealed class StartGreetingDayLedger
{
    private readonly object _gate = new();
    private DateOnly _day;
    private int _modelCalls;

    public bool TryReserveModelCall(DateOnly day)
    {
        lock (_gate)
        {
            if (day != _day)
            {
                _day = day;
                _modelCalls = 0;
            }

            if (_modelCalls >= StartGreetingDefaults.MaxModelCallsPerDay)
            {
                return false;
            }

            _modelCalls++;
            return true;
        }
    }
}
