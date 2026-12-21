// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.PluginKit.Cli;

/// <summary>
/// The text streams of a command run and the way a secret is asked for, so tests can replace both.
/// </summary>
/// <param name="output">Normal output</param>
/// <param name="error">Error output</param>
/// <param name="inputRedirected">True when nobody can type an answer</param>
/// <param name="promptSecret">Asks for a secret without showing it; null when there is no prompt</param>
public sealed class CliConsole(TextWriter output, TextWriter error, bool inputRedirected, Func<string, string?>? promptSecret)
{
    public TextWriter Out { get; } = output;

    public TextWriter Error { get; } = error;

    public bool CanPrompt => !inputRedirected && promptSecret is not null;

    public static CliConsole System() => new(Console.Out, Console.Error, Console.IsInputRedirected, HiddenPrompt.Read);

    /// <summary>
    /// Asks for a secret value; the answer is never echoed.
    /// </summary>
    /// <param name="prompt">The question</param>
    public string? PromptSecret(string prompt) => promptSecret?.Invoke(prompt);
}
