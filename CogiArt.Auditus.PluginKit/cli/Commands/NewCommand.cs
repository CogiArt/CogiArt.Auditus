// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;
using CogiArt.Auditus.PluginKit.Cli.Packaging;

namespace CogiArt.Auditus.PluginKit.Cli.Commands;

/// <summary>
/// <c>new &lt;id&gt;</c>: copies the template (which travels next to the tool) into a new folder named like the id and sets the id in
/// its manifest. The folder must not exist yet. <c>--out &lt;folder&gt;</c> names the folder to create it in.
/// </summary>
public sealed partial class NewCommand : ICliCommand
{
    private const string TemplateFolder = "template";

    public string Name => "new";

    public Task<int> RunAsync(ParsedArguments arguments, CliConsole console, CancellationToken cancellationToken)
    {
        if (arguments.Positional.Count != 1)
        {
            throw new CliException(ExitCodes.Usage, "Usage: auditus-plugin new <id>");
        }

        var id = arguments.Positional[0];
        if (!PluginManifestRules.IsId(id))
        {
            throw new CliException(ExitCodes.Usage, "The id must be a lower-case letter followed by 2 to 39 lower-case letters, digits or dashes.");
        }

        var template = Path.Combine(AppContext.BaseDirectory, TemplateFolder);
        if (!Directory.Exists(template))
        {
            throw new CliException(ExitCodes.FileProblem, "The template is missing next to the tool. Copy CogiArt.Auditus.PluginKit/template by hand.");
        }

        var target = Path.Combine(arguments.Single("out") ?? Directory.GetCurrentDirectory(), id);
        if (Directory.Exists(target) || File.Exists(target))
        {
            throw new CliException(ExitCodes.FileProblem, $"{target} already exists. Choose another id or remove it first.");
        }

        Copy(template, target);
        var manifestPath = Path.Combine(target, PluginFolder.ManifestFile);
        File.WriteAllText(manifestPath, IdPattern().Replace(File.ReadAllText(manifestPath), "${before}" + id + "${after}", 1));
        console.Out.WriteLine($"Created {target}");
        console.Out.WriteLine("Next: cd into it, run \"npm ci\", edit manifest.json and src/plugin.ts, then \"npm run build\" and \"auditus-plugin validate .\".");
        return Task.FromResult(ExitCodes.Ok);
    }

    private static void Copy(string source, string target)
    {
        Directory.CreateDirectory(target);
        foreach (var file in Directory.EnumerateFiles(source))
        {
            File.Copy(file, Path.Combine(target, Path.GetFileName(file)));
        }

        foreach (var folder in Directory.EnumerateDirectories(source))
        {
            Copy(folder, Path.Combine(target, Path.GetFileName(folder)));
        }
    }

    [GeneratedRegex("(?<before>\"id\"\\s*:\\s*\")[^\"]*(?<after>\")", RegexOptions.CultureInvariant)]
    private static partial Regex IdPattern();
}
