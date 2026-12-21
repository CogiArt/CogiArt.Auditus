// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.PluginKit.Cli;

/// <summary>
/// Ends a command with a message for the person at the console and one of the <see cref="ExitCodes"/>. The message never holds a secret.
/// </summary>
/// <param name="exitCode">The exit code of the process</param>
/// <param name="message">The plain sentence that is printed</param>
public sealed class CliException(int exitCode, string message) : Exception(message)
{
    public int ExitCode { get; } = exitCode;
}
