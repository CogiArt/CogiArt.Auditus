// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;

namespace CogiArt.Auditus.PluginKit.Cli.Live;

/// <summary>
/// Reads the options of a live run and checks them against the manifest. A secret field given as <c>--set</c> is refused without
/// printing its value.
/// </summary>
public static class LiveOptionsReader
{
    private const int DefaultSinceDays = 7;
    private const char Assign = '=';
    private const string TimeFormat = "yyyy-MM-dd'T'HH:mm:ss'Z'";

    /// <param name="arguments">The parsed command line</param>
    /// <param name="manifest">The manifest of the plugin</param>
    /// <param name="now">The time of the run</param>
    public static LiveOptions Read(ParsedArguments arguments, PluginManifest manifest, DateTime now)
    {
        var mode = arguments.Single("live") switch
        {
            "check" => LiveMode.Check,
            "read" => LiveMode.Read,
            "readOne" => LiveMode.ReadOne,
            _ => throw new CliException(ExitCodes.Usage, "--live needs check, read or readOne."),
        };

        var settings = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var assignment in arguments.All("set"))
        {
            var separator = assignment.IndexOf(Assign);
            if (separator <= 0)
            {
                throw new CliException(ExitCodes.Usage, "--set needs the form key=value.");
            }

            var key = assignment[..separator];
            var field = manifest.Fields.FirstOrDefault(candidate => candidate.Key == key)
                ?? throw new CliException(ExitCodes.Usage, $"The plugin has no field {key}.");
            if (field.Type == PluginFieldType.Secret)
            {
                throw new CliException(
                    ExitCodes.SecretProblem,
                    $"The field {key} is a secret. Never give it as an argument. Set the environment variable {SecretReader.VariableOf(key)} or type it at the prompt.");
            }

            settings[key] = assignment[(separator + 1)..];
        }

        var missing = manifest.Fields.Where(field => field.Type != PluginFieldType.Secret && field.Required && !settings.ContainsKey(field.Key)).ToList();
        if (missing.Count > 0)
        {
            throw new CliException(ExitCodes.Usage, "Missing field value(s): " + string.Join(", ", missing.Select(field => $"--set {field.Key}=<value>")) + ".");
        }

        var max = ChannelPluginLimits.MaxMessages;
        if (arguments.Single("max") is { } maxText
            && (!int.TryParse(maxText, NumberStyles.None, CultureInfo.InvariantCulture, out max) || max < 1 || max > ChannelPluginLimits.MaxMessages))
        {
            throw new CliException(ExitCodes.Usage, $"--max needs a number from 1 to {ChannelPluginLimits.MaxMessages}.");
        }

        if (mode == LiveMode.ReadOne && arguments.Single("id") is null)
        {
            throw new CliException(ExitCodes.Usage, "--live readOne needs --id.");
        }

        return new LiveOptions(
            mode, settings, arguments.Single("state"), SinceOf(arguments.Single("since"), now), max,
            arguments.Single("id"), arguments.Single("conversation"), arguments.Single("account-id"), arguments.Single("account-name"));
    }

    private static DateTime SinceOf(string? text, DateTime now)
    {
        if (text is null)
        {
            return now.AddDays(-DefaultSinceDays);
        }

        if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var days))
        {
            return now.AddDays(-days);
        }

        return DateTime.TryParseExact(text, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var since)
            ? since
            : throw new CliException(ExitCodes.Usage, "--since needs a number of days or a time like 2026-12-01T00:00:00Z.");
    }
}
