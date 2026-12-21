// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.PluginKit.Cli.Packaging;

namespace CogiArt.Auditus.PluginKit.Cli.Replay;

/// <summary>
/// Plays a list of recordings against one package and prints PASS or FAIL for each, with every difference under a failed one.
/// </summary>
public static class ReplaySuite
{
    private const string Indent = "      ";

    /// <param name="loaded">The package under test</param>
    /// <param name="recordingPath">A recording file or a folder of recordings</param>
    /// <param name="console">Where the report goes</param>
    /// <param name="cancellationToken">Cancels the run</param>
    /// <returns><see cref="ExitCodes.Ok"/> when every recording passed, else <see cref="ExitCodes.Differences"/></returns>
    public static async Task<int> RunAsync(LoadedPackage loaded, string recordingPath, CliConsole console, CancellationToken cancellationToken)
    {
        var files = RecordingFiles.Resolve(recordingPath);
        var failed = 0;
        foreach (var file in files)
        {
            var name = Path.GetFileName(file);
            IReadOnlyList<string> differences;
            try
            {
                differences = (await ReplayPlayer.PlayAsync(loaded.Package, RecordingReader.Read(file), cancellationToken)).Differences;
            }
            catch (RecordingInvalidException invalid)
            {
                differences = [invalid.Message];
            }

            console.Out.WriteLine($"{(differences.Count == 0 ? "PASS" : "FAIL")}  {name}");
            foreach (var difference in differences)
            {
                console.Out.WriteLine(Indent + difference.Replace("\n", "\n" + Indent));
            }

            failed += differences.Count > 0 ? 1 : 0;
        }

        console.Out.WriteLine($"{files.Count} recording(s): {files.Count - failed} passed, {failed} with differences.");
        return failed == 0 ? ExitCodes.Ok : ExitCodes.Differences;
    }
}
