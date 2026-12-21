// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Background;

namespace CogiArt.Auditus.Tests.Api;

internal sealed class CountingPipelineStatusStore : IPipelineStatusStore
{
    private readonly InMemoryPipelineStatusStore _inner = new();
    private int _endCount;

    internal int EndCount => Volatile.Read(ref _endCount);

    public void Begin(DateTime startedUtc) => _inner.Begin(startedUtc);

    public void End(PipelineLastPass pass)
    {
        Interlocked.Increment(ref _endCount);
        _inner.End(pass);
    }

    public PipelineStatusSnapshot Snapshot() => _inner.Snapshot();
}
