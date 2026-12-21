// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.ChannelPlugins;

namespace CogiArt.Auditus.PluginKit.Cli.Live;

/// <summary>
/// Collects the values of the secret fields for a live run: from the environment variable <c>AUDITUS_PLUGIN_SECRET_&lt;KEY&gt;</c>,
/// else from a hidden prompt when somebody can type. A secret is never an argument and never printed.
/// </summary>
public static class SecretReader
{
    private const string VariablePrefix = "AUDITUS_PLUGIN_SECRET_";

    /// <summary>
    /// The name of the environment variable of a secret field.
    /// </summary>
    /// <param name="key">The field key</param>
    public static string VariableOf(string key) => VariablePrefix + key.ToUpperInvariant();

    /// <param name="manifest">The manifest of the plugin</param>
    /// <param name="console">The console that may ask</param>
    /// <param name="environment">Reads an environment variable; null when it is not set</param>
    public static PluginSecretValues Collect(PluginManifest manifest, CliConsole console, Func<string, string?> environment)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var field in manifest.Fields.Where(field => field.Type == PluginFieldType.Secret))
        {
            var value = environment(VariableOf(field.Key));
            if (string.IsNullOrEmpty(value) && console.CanPrompt)
            {
                value = console.PromptSecret($"{field.Label} ({field.Key}): ");
            }

            if (!string.IsNullOrEmpty(value))
            {
                values[field.Key] = value;
            }
            else if (field.Required)
            {
                throw new CliException(
                    ExitCodes.SecretProblem,
                    $"The secret {field.Key} is missing. Set the environment variable {VariableOf(field.Key)}; nobody can type at the prompt here.");
            }
        }

        return new PluginSecretValues(values);
    }
}
