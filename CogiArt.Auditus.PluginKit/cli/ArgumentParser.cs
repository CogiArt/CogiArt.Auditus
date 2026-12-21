// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.PluginKit.Cli;

/// <summary>
/// Splits the command line into command, positional values and options. An unknown option is refused by name only, so a value typed
/// by mistake (a secret) is never echoed.
/// </summary>
public static class ArgumentParser
{
    public const string HelpOption = "help";

    private const string OptionPrefix = "--";
    private const char ValueSeparator = '=';

    private static readonly HashSet<string> ValueOptions = new(StringComparer.Ordinal)
    {
        "replay", "live", "set", "key", "state", "since", "max", "id", "conversation", "account-id", "account-name", "out",
    };

    private static readonly HashSet<string> FlagOptions = new(StringComparer.Ordinal) { HelpOption };

    /// <param name="args">The raw arguments</param>
    public static ParsedArguments Parse(IReadOnlyList<string> args)
    {
        var positional = new List<string>();
        var options = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        for (var index = 0; index < args.Count; index++)
        {
            var token = args[index];
            if (!token.StartsWith(OptionPrefix, StringComparison.Ordinal))
            {
                positional.Add(token);
                continue;
            }

            var body = token[OptionPrefix.Length..];
            var separator = body.IndexOf(ValueSeparator);
            var name = separator < 0 ? body : body[..separator];
            if (FlagOptions.Contains(name) && separator < 0)
            {
                Add(options, name, string.Empty);
            }
            else if (ValueOptions.Contains(name))
            {
                if (separator >= 0)
                {
                    Add(options, name, body[(separator + 1)..]);
                }
                else if (index + 1 < args.Count)
                {
                    Add(options, name, args[++index]);
                }
                else
                {
                    throw new CliException(ExitCodes.Usage, $"The option --{name} needs a value.");
                }
            }
            else
            {
                throw new CliException(ExitCodes.Usage, $"The option --{name} is not known.");
            }
        }

        var command = positional.Count > 0 ? positional[0] : string.Empty;
        return new ParsedArguments(
            command,
            positional.Skip(1).ToList(),
            options.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<string>)pair.Value, StringComparer.Ordinal));
    }

    private static void Add(Dictionary<string, List<string>> options, string name, string value)
    {
        if (!options.TryGetValue(name, out var values))
        {
            values = [];
            options[name] = values;
        }

        values.Add(value);
    }
}
