// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.PluginKit.Cli.Packaging;

/// <summary>
/// A plugin project folder: where its package files are (the folder <c>dist</c> that <c>npm run build</c> writes), and which of them
/// are older than the sources they come from.
/// </summary>
public static class PluginFolder
{
    public const string DistFolder = "dist";
    public const string SourceFolder = "src";
    public const string ManifestFile = "manifest.json";
    public const string ScriptFile = "plugin.js";
    public const string SourceFile = "plugin.ts";
    public const string TranslationFolder = "i18n";

    private static readonly string[] CopiedFiles = [ManifestFile, "README.md", "LICENSE"];

    /// <summary>
    /// The folder whose files are the package: <c>dist</c> of a project, or the folder itself when it already holds a built package.
    /// </summary>
    /// <param name="folder">The folder the person named</param>
    public static string PackageRoot(string folder)
    {
        var dist = Path.Combine(folder, DistFolder);
        if (File.Exists(Path.Combine(dist, ManifestFile)))
        {
            return dist;
        }

        if (File.Exists(Path.Combine(folder, ManifestFile)) && File.Exists(Path.Combine(folder, ScriptFile)))
        {
            return folder;
        }

        throw new CliException(
            ExitCodes.FileProblem,
            $"The folder {folder} has no built package. Run \"npm run build\" in it first, or use \"auditus-plugin pack\".");
    }

    /// <summary>
    /// The names of package files in <c>dist</c> that differ from their source in the project, so the build is out of date.
    /// </summary>
    /// <param name="folder">The project folder</param>
    public static IReadOnlyList<string> StaleFiles(string folder)
    {
        var dist = Path.Combine(folder, DistFolder);
        if (!Directory.Exists(dist))
        {
            return [];
        }

        var pairs = new List<(string Source, string Built, string Name)>
        {
            (Path.Combine(folder, SourceFolder, SourceFile), Path.Combine(dist, SourceFile), SourceFile),
        };
        pairs.AddRange(CopiedFiles.Select(name => (Path.Combine(folder, name), Path.Combine(dist, name), name)));
        var translations = Path.Combine(folder, TranslationFolder);
        if (Directory.Exists(translations))
        {
            pairs.AddRange(Directory.EnumerateFiles(translations).Select(file =>
                (file, Path.Combine(dist, TranslationFolder, Path.GetFileName(file)), TranslationFolder + "/" + Path.GetFileName(file))));
        }

        return pairs
            .Where(pair => File.Exists(pair.Source) && !SameContent(pair.Source, pair.Built))
            .Select(pair => pair.Name)
            .ToList();
    }

    private static bool SameContent(string source, string built) =>
        File.Exists(built)
        && PackageFiles.NormaliseLineEnds(File.ReadAllBytes(source)).AsSpan().SequenceEqual(PackageFiles.NormaliseLineEnds(File.ReadAllBytes(built)));
}
