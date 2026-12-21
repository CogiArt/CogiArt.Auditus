// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.PluginKit.Cli;

/// <summary>
/// The command line after parsing: the command word, the positional values and the options with their values.
/// </summary>
/// <param name="Command">The command word, or an empty string</param>
/// <param name="Positional">The values that are not options</param>
/// <param name="Options">Every option by name without dashes; a repeated option has several values</param>
public sealed record ParsedArguments(
    string Command, IReadOnlyList<string> Positional, IReadOnlyDictionary<string, IReadOnlyList<string>> Options)
{
    public bool Has(string name) => Options.ContainsKey(name);

    /// <summary>
    /// The one value of an option, or null; a repeated option is a usage error.
    /// </summary>
    /// <param name="name">The option name without dashes</param>
    public string? Single(string name)
    {
        if (!Options.TryGetValue(name, out var values))
        {
            return null;
        }

        return values.Count == 1 ? values[0] : throw new CliException(ExitCodes.Usage, $"The option --{name} may be given only once.");
    }

    public IReadOnlyList<string> All(string name) => Options.TryGetValue(name, out var values) ? values : [];
}
