// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.PluginKit.Cli.Packaging;
using CogiArt.Auditus.PluginKit.Cli.Reporting;

namespace CogiArt.Auditus.PluginKit.Cli.Commands;

/// <summary>
/// <c>validate &lt;folder|zip&gt;</c>: reads the package with the server's own package reader and rules and prints the access summary
/// the way the install preview shows it. Exit code 3 with the server's refusal word when the server would refuse it.
/// </summary>
public sealed class ValidateCommand : ICliCommand
{
    public string Name => "validate";

    public Task<int> RunAsync(ParsedArguments arguments, CliConsole console, CancellationToken cancellationToken)
    {
        if (arguments.Positional.Count != 1)
        {
            throw new CliException(ExitCodes.Usage, "Usage: auditus-plugin validate <folder|zip>");
        }

        var loaded = PackageSource.Load(arguments.Positional[0]);
        console.Out.WriteLine("The server accepts this package.");
        console.Out.WriteLine();
        AccessReport.Write(loaded, console.Out);
        return Task.FromResult(ExitCodes.Ok);
    }
}
