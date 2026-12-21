// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.PluginKit.Cli.Live;
using CogiArt.Auditus.PluginKit.Cli.Packaging;
using CogiArt.Auditus.PluginKit.Cli.Replay;

namespace CogiArt.Auditus.PluginKit.Cli.Commands;

/// <summary>
/// <c>run &lt;folder|zip&gt; --replay &lt;file|folder&gt;</c> plays recordings through the server's real sandbox with the recorded
/// answers instead of the network and compares the result (exit code 1 on any difference).
/// <c>run &lt;folder|zip&gt; --live check|read|readOne</c> runs against the real channel through the guarded client; settings come as
/// <c>--set key=value</c>, secrets only from AUDITUS_PLUGIN_SECRET_&lt;KEY&gt; or a hidden prompt.
/// </summary>
public sealed class RunCommand : ICliCommand
{
    public string Name => "run";

    public async Task<int> RunAsync(ParsedArguments arguments, CliConsole console, CancellationToken cancellationToken)
    {
        const string usage = "Usage: auditus-plugin run <folder|zip> --replay <file|folder>   or   auditus-plugin run <folder|zip> --live check|read|readOne";
        if (arguments.Positional.Count != 1 || arguments.Has("replay") == arguments.Has("live"))
        {
            throw new CliException(ExitCodes.Usage, usage);
        }

        if (arguments.Has("replay") && (arguments.Has("set") || arguments.Has("state") || arguments.Has("since")))
        {
            throw new CliException(ExitCodes.Usage, "--set, --state and --since belong to --live. A recording holds its own settings and state.");
        }

        var loaded = PackageSource.Load(arguments.Positional[0]);
        foreach (var warning in loaded.Warnings)
        {
            console.Out.WriteLine("Warning: " + warning);
        }

        if (arguments.Has("replay"))
        {
            return await ReplaySuite.RunAsync(loaded, arguments.Single("replay")!, console, cancellationToken);
        }

        var options = LiveOptionsReader.Read(arguments, loaded.Package.Manifest, DateTime.UtcNow);
        var secrets = SecretReader.Collect(loaded.Package.Manifest, console, Environment.GetEnvironmentVariable);
        return await LiveRunner.RunAsync(loaded, options, secrets, console, cancellationToken);
    }
}
