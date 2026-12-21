// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.PluginKit.Cli.Replay;

/// <summary>
/// Finds the recording files a person named: one file, or every <c>*.json</c> file of a folder in name order.
/// </summary>
public static class RecordingFiles
{
    private const string Pattern = "*.json";

    /// <param name="path">A recording file or a folder of recordings</param>
    public static IReadOnlyList<string> Resolve(string path)
    {
        if (File.Exists(path))
        {
            return [path];
        }

        if (!Directory.Exists(path))
        {
            throw new CliException(ExitCodes.FileProblem, $"The recording file or folder {path} does not exist.");
        }

        var files = Directory.EnumerateFiles(path, Pattern).Order(StringComparer.Ordinal).ToList();
        return files.Count > 0 ? files : throw new CliException(ExitCodes.FileProblem, $"The folder {path} holds no recording (*.json).");
    }
}
