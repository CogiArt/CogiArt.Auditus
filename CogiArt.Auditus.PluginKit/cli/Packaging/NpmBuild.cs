// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;

namespace CogiArt.Auditus.PluginKit.Cli.Packaging;

/// <summary>
/// Runs <c>npm run build</c> of a plugin project (the type check and the bundle) and shows its output.
/// </summary>
public static class NpmBuild
{
    private const int TimeoutMinutes = 5;
    private const string PackageFile = "package.json";
    private const string ModulesFolder = "node_modules";

    /// <summary>
    /// Builds the project; a failing build is a <see cref="ExitCodes.BuildFailed"/> error.
    /// </summary>
    /// <param name="folder">The plugin project folder</param>
    /// <param name="console">Where the output of npm is shown</param>
    /// <param name="cancellationToken">Cancels the build</param>
    public static async Task RunAsync(string folder, CliConsole console, CancellationToken cancellationToken)
    {
        if (!File.Exists(Path.Combine(folder, PackageFile)))
        {
            throw new CliException(ExitCodes.FileProblem, $"The folder {folder} is not a plugin project (no package.json).");
        }

        if (!Directory.Exists(Path.Combine(folder, ModulesFolder)))
        {
            throw new CliException(ExitCodes.BuildFailed, "The packages of the project are not installed. Run \"npm ci\" in the folder first.");
        }

        var start = OperatingSystem.IsWindows()
            ? new ProcessStartInfo("cmd.exe", "/c npm run build")
            : new ProcessStartInfo("npm", "run build");
        start.WorkingDirectory = folder;
        start.RedirectStandardOutput = true;
        start.RedirectStandardError = true;
        start.UseShellExecute = false;

        Process process;
        try
        {
            process = Process.Start(start) ?? throw new CliException(ExitCodes.BuildFailed, "npm could not be started.");
        }
        catch (System.ComponentModel.Win32Exception)
        {
            throw new CliException(ExitCodes.BuildFailed, "npm could not be started. Install Node.js 22.22 or newer (or 24.14 or newer).");
        }

        using (process)
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            limit.CancelAfter(TimeSpan.FromMinutes(TimeoutMinutes));
            var output = PumpAsync(process.StandardOutput, console.Out);
            var error = PumpAsync(process.StandardError, console.Out);
            try
            {
                await process.WaitForExitAsync(limit.Token);
            }
            catch (OperationCanceledException)
            {
                process.Kill(entireProcessTree: true);
                throw new CliException(ExitCodes.BuildFailed, $"The build did not finish within {TimeoutMinutes} minutes.");
            }

            await Task.WhenAll(output, error);
            if (process.ExitCode != 0)
            {
                throw new CliException(ExitCodes.BuildFailed, "The build failed. Fix the errors above and run the command again.");
            }
        }
    }

    private static async Task PumpAsync(StreamReader source, TextWriter target)
    {
        while (await source.ReadLineAsync() is { } line)
        {
            lock (target)
            {
                target.WriteLine(line);
            }
        }
    }
}
