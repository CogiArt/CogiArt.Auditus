// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.PluginKit.Cli.Commands;

/// <summary>
/// One command word of <c>auditus-plugin</c>.
/// </summary>
public interface ICliCommand
{
    string Name { get; }

    /// <summary>
    /// Runs the command and returns one of the <see cref="ExitCodes"/>. A <see cref="CliException"/> ends it with its own code.
    /// </summary>
    /// <param name="arguments">The parsed command line</param>
    /// <param name="console">Where the output goes</param>
    /// <param name="cancellationToken">Cancels the command</param>
    Task<int> RunAsync(ParsedArguments arguments, CliConsole console, CancellationToken cancellationToken);
}
