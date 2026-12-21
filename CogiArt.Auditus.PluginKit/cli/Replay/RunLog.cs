// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Infrastructure.ChannelPlugins;
using Microsoft.Extensions.Logging;

namespace CogiArt.Auditus.PluginKit.Cli.Replay;

/// <summary>
/// Collects the lines the server's runner logs when a run ends badly. They name the plugin id, the outcome and the type name of an
/// exception, never the text of an error; the kit shows them as the host log.
/// </summary>
public sealed class RunLog : ILogger<ChannelPluginRunner>
{
    private readonly List<string> _lines = [];

    public IReadOnlyList<string> Lines => _lines;

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        _lines.Add(formatter(state, exception));
    }
}
