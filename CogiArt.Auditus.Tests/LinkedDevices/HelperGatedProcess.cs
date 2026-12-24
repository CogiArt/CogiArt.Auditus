// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Infrastructure.LinkedDevices;

namespace CogiArt.Auditus.Tests.LinkedDevices;

/// <summary>
/// The process of an in-process fake with gates on two pipes, to force the order of a write and its answer.
/// </summary>
/// <param name="inner">The process side of the fake</param>
internal sealed class HelperGatedProcess(FakeHelperProcess inner) : IHelperProcess
{
    internal HelperGatedStdinStream Stdin { get; } = new(inner.StandardInput);

    internal HelperGatedStdoutStream Stdout { get; } = new(inner.StandardOutput);

    public int ProcessId => inner.ProcessId;

    public Stream StandardInput => Stdin;

    public Stream StandardOutput => Stdout;

    public Stream StandardError => inner.StandardError;

    public bool HasExited => inner.HasExited;

    public Task WaitForExitAsync(CancellationToken cancellationToken) => inner.WaitForExitAsync(cancellationToken);

    public void SignalTerminate() => inner.SignalTerminate();

    public ValueTask DisposeAsync() => inner.DisposeAsync();
}
