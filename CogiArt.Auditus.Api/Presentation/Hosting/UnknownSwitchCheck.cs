// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Presentation.Hosting;

/// <summary>
/// Finds a command line switch this version does not know. The configuration would swallow it and a second server would start, for example
/// when a script calls a command of a newer release. Configuration goes through: a name with a section (<c>--Logging:LogLevel:Default</c>),
/// a name with its value after an equals sign as long as it has no hyphen (the commands of the app have one, settings have none), and the
/// host settings below with their value as the next argument.
/// </summary>
public static class UnknownSwitchCheck
{
    public const int WrongCallExitCode = 2;

    private const string Prefix = "--";
    private const char ValueSeparator = '=';
    private const char Hyphen = '-';

    private static readonly HashSet<string> HostSettings = new(StringComparer.OrdinalIgnoreCase)
    {
        WebHostDefaults.ServerUrlsKey, HostDefaults.EnvironmentKey, HostDefaults.ContentRootKey, HostDefaults.ApplicationKey,
        WebHostDefaults.WebRootKey, WebHostDefaults.HttpPortsKey, WebHostDefaults.HttpsPortsKey,
    };

    /// <param name="args">The arguments left for the configuration, without a command this version knows</param>
    /// <returns>The first unknown switch without its value; null when there is none</returns>
    public static string? Find(IReadOnlyList<string> args)
    {
        for (var index = 0; index < args.Count; index++)
        {
            if (!args[index].StartsWith(Prefix, StringComparison.Ordinal))
            {
                continue;
            }

            var parts = args[index].Split(ValueSeparator, 2);
            var hasOwnValue = parts.Length > 1;
            if (!IsConfiguration(parts[0][Prefix.Length..], hasOwnValue))
            {
                return parts[0];
            }

            if (!hasOwnValue && index + 1 < args.Count && !args[index + 1].StartsWith(Prefix, StringComparison.Ordinal))
            {
                index++;
            }
        }

        return null;
    }

    /// <param name="unknown">The switch without its value</param>
    public static string Message(string unknown) =>
        $"Unknown switch {unknown}: this version has no such command. Nothing was started or changed.";

    private static bool IsConfiguration(string name, bool hasOwnValue) =>
        name.Contains(ConfigurationPath.KeyDelimiter, StringComparison.Ordinal)
        || HostSettings.Contains(name)
        || (hasOwnValue && !name.Contains(Hyphen, StringComparison.Ordinal));
}
