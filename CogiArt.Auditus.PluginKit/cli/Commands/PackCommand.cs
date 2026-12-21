// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.PluginKit.Cli.Packaging;

namespace CogiArt.Auditus.PluginKit.Cli.Commands;

/// <summary>
/// <c>pack [folder]</c>: runs <c>npm run build</c> of the project (type check and bundle), reads the result with the server's package
/// reader, and writes <c>&lt;id&gt;-&lt;version&gt;.zip</c> as a reproducible ZIP: entries sorted by name, fixed time, no compression,
/// LF line ends. The same source gives the same hash. <c>--out &lt;folder&gt;</c> names where to write it (default: the current folder).
/// </summary>
public sealed class PackCommand : ICliCommand
{
    public string Name => "pack";

    public async Task<int> RunAsync(ParsedArguments arguments, CliConsole console, CancellationToken cancellationToken)
    {
        if (arguments.Positional.Count > 1)
        {
            throw new CliException(ExitCodes.Usage, "Usage: auditus-plugin pack [folder]");
        }

        var folder = arguments.Positional.Count == 1 ? arguments.Positional[0] : ".";
        await NpmBuild.RunAsync(folder, console, cancellationToken);
        var loaded = PackageSource.Load(folder);
        var manifest = loaded.Package.Manifest;
        var outFolder = arguments.Single("out") ?? Directory.GetCurrentDirectory();
        Directory.CreateDirectory(outFolder);
        var path = Path.Combine(outFolder, $"{manifest.Id}-{manifest.Version}.zip");
        await File.WriteAllBytesAsync(path, loaded.Zip, cancellationToken);
        console.Out.WriteLine($"Wrote {path}");
        console.Out.WriteLine($"{loaded.Zip.Length} bytes, {loaded.Entries.Count} entries, SHA-256 {loaded.Package.Sha256}");
        console.Out.WriteLine("The package is not signed. Use \"auditus-plugin sign\" to add a publisher signature.");
        return ExitCodes.Ok;
    }
}
