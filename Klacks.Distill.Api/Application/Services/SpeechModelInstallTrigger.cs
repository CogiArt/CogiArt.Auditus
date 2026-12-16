// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Wakes the background installation of the speech models when the owner chose another recognition model, so the model is loaded at
/// once and not only after a restart (one instance for the whole application). Several requests before the next pass count as one.
/// </summary>
public sealed class SpeechModelInstallTrigger : IDisposable
{
    private readonly SemaphoreSlim _requested = new(0, 1);
    private readonly Lock _lock = new();

    public void Request()
    {
        lock (_lock)
        {
            if (_requested.CurrentCount == 0)
            {
                _requested.Release();
            }
        }
    }

    /// <summary>Completes when a pass was requested.</summary>
    /// <param name="cancellationToken">Ends the wait</param>
    public Task WaitAsync(CancellationToken cancellationToken) => _requested.WaitAsync(cancellationToken);

    public void Dispose() => _requested.Dispose();
}
