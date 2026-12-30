// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>The voice of the shared settings as a test sets it; null while the own voice applies.</summary>
internal sealed class FakeHouseVoice : IHouseVoice
{
    internal string? Voice { get; set; }

    public Task<string?> CurrentAsync(CancellationToken cancellationToken) => Task.FromResult(Voice);

    public Task<bool> RefreshAsync(CancellationToken cancellationToken) => Task.FromResult(false);
}
