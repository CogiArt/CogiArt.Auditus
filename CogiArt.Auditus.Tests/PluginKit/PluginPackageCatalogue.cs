// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace CogiArt.Auditus.Tests.PluginKit;

/// <summary>
/// Finds the committed plugin packages, their index and their readable sources in the repository.
/// </summary>
public static class PluginPackageCatalogue
{
    private const string PluginsFolder = "CogiArt.Auditus.Plugins";
    private const string PackagesFolder = "packages";
    private const string IndexFile = "index.json";
    private const string RecordingsFolder = "recordings";

    public static string PluginsRoot { get; } = FindPluginsRoot();

    public static string PackagesRoot => Path.Combine(PluginsRoot, PackagesFolder);

    public static string SourceOf(string id) => Path.Combine(PluginsRoot, id);

    public static string ZipOf(PluginIndexEntry entry) => Path.Combine(PackagesRoot, entry.Download);

    public static IReadOnlyList<PluginIndexEntry> Index()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(PackagesRoot, IndexFile)));
        return document.RootElement.GetProperty("packages").EnumerateArray()
            .Select(item => new PluginIndexEntry(
                item.GetProperty("id").GetString()!,
                item.GetProperty("version").GetString()!,
                item.GetProperty("sha256").GetString()!,
                item.GetProperty("size").GetInt64(),
                item.GetProperty("signed").GetBoolean(),
                item.GetProperty("download").GetString()!))
            .ToList();
    }

    public static IEnumerable<TestCaseData> RecordingCases()
    {
        foreach (var entry in Index())
        {
            var folder = Path.Combine(SourceOf(entry.Id), RecordingsFolder);
            foreach (var file in Directory.EnumerateFiles(folder, "*.json").Order(StringComparer.Ordinal))
            {
                yield return new TestCaseData(entry.Id, file).SetName($"{entry.Id}/{Path.GetFileNameWithoutExtension(file)}");
            }
        }
    }

    public static IEnumerable<TestCaseData> PackageCases() =>
        Index().Select(entry => new TestCaseData(entry).SetName(entry.Id));

    private static string FindPluginsRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, PluginsFolder)))
        {
            directory = directory.Parent;
        }

        return directory is null
            ? throw new InvalidOperationException("The folder CogiArt.Auditus.Plugins was not found above the test directory.")
            : Path.Combine(directory.FullName, PluginsFolder);
    }
}
