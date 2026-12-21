// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace CogiArt.Auditus.Tests.PluginKit;

/// <summary>
/// The shared manifest cases of the kit (<c>CogiArt.Auditus.PluginKit/manifest-cases</c>): each file holds a manifest and the verdict
/// the host gives it, the wire word of the refusal or <c>valid</c>.
/// </summary>
public static class PluginManifestCases
{
    public const string ValidVerdict = "valid";

    private const string KitFolder = "CogiArt.Auditus.PluginKit";
    private const string CasesFolder = "manifest-cases";

    public static string Folder { get; } = FindFolder();

    public static IEnumerable<TestCaseData> All()
    {
        foreach (var file in Directory.EnumerateFiles(Folder, "*.json").Order(StringComparer.Ordinal))
        {
            using var document = JsonDocument.Parse(File.ReadAllText(file));
            var root = document.RootElement;
            yield return new TestCaseData(root.GetProperty("manifest").GetRawText(), root.GetProperty("verdict").GetString()!)
                .SetName(Path.GetFileNameWithoutExtension(file));
        }
    }

    private static string FindFolder()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, KitFolder, CasesFolder)))
        {
            directory = directory.Parent;
        }

        return directory is null
            ? throw new InvalidOperationException("The folder CogiArt.Auditus.PluginKit/manifest-cases was not found above the test directory.")
            : Path.Combine(directory.FullName, KitFolder, CasesFolder);
    }
}
