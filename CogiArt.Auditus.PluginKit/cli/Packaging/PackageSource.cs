// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;
using CogiArt.Auditus.Api.Infrastructure.ChannelPlugins;

namespace CogiArt.Auditus.PluginKit.Cli.Packaging;

/// <summary>
/// Turns what the person named (a plugin folder or a ZIP file) into a package that the server's own <see cref="PluginPackageReader"/>
/// accepted. A folder goes through the same reproducible ZIP that <c>pack</c> writes, so what is checked is what would be installed.
/// </summary>
public static class PackageSource
{
    /// <summary>
    /// Loads and validates a package.
    /// </summary>
    /// <param name="path">A plugin project folder, a built package folder or a ZIP file</param>
    public static LoadedPackage Load(string path)
    {
        if (Directory.Exists(path))
        {
            var entries = PackageFiles.ReadFolder(PluginFolder.PackageRoot(path));
            return Check(StoredZipWriter.Build(entries), PluginFolder.StaleFiles(path).Select(StaleWarning).ToList());
        }

        if (File.Exists(path))
        {
            return Check(File.ReadAllBytes(path), []);
        }

        throw new CliException(ExitCodes.FileProblem, $"The file or folder {path} does not exist.");
    }

    /// <summary>
    /// Validates ZIP bytes with the server's reader and its compiled-in publisher key.
    /// </summary>
    /// <param name="zip">The package bytes</param>
    /// <param name="warnings">The warnings to carry along</param>
    public static LoadedPackage Check(byte[] zip, IReadOnlyList<string> warnings)
    {
        var result = new PluginPackageReader(PluginSigningKey.Embedded(), new PluginScriptShape()).Read(zip);
        if (!result.IsOk)
        {
            var refusal = result.Refusal!.Value;
            throw new CliException(
                ExitCodes.PackageRefused, $"The package is refused: {PluginPackageRefusalWords.Of(refusal)}. {Explain(refusal, zip)}");
        }

        return new LoadedPackage(result.Package, zip, PackageFiles.ReadZip(zip), warnings);
    }

    private static string Explain(PluginPackageRefusal refusal, byte[] zip)
    {
        if (refusal == PluginPackageRefusal.ScriptInvalid
            && PackageFiles.ReadZip(zip).TryGetValue(PluginPackageReader.ScriptEntry, out var script))
        {
            return ScriptDiagnosis.Of(Encoding.UTF8.GetString(script));
        }

        return RefusalText.Of(refusal);
    }

    private static string StaleWarning(string name) =>
        $"{name} in dist differs from its source. Run \"npm run build\" so the package matches your sources.";
}
