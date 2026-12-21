// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.ChannelPlugins;
using CogiArt.Auditus.PluginKit.Cli.Packaging;

namespace CogiArt.Auditus.PluginKit.Cli.Reporting;

/// <summary>
/// Prints what the install preview of Auditus shows an owner: who wrote the package, whether it is signed, what the owner has to
/// enter, which hosts and routes the plugin can reach (fixed hosts first, every POST route with its reason) and the honest limit.
/// The data comes from <see cref="PluginAccessSummary"/>, the same class the server uses.
/// </summary>
public static class AccessReport
{
    private const string UnsignedWarning = "Not signed. Auditus installs an unsigned package with a warning; a signature only says who published it.";
    private const string LimitNote =
        "Limit: a plugin can pass on what it reads to the hosts it declares, inside a path, a query or a body value. "
        + "Auditus cannot tell this from a normal request. Judge the hosts above.";

    /// <param name="loaded">The package the server's reader accepted</param>
    /// <param name="output">Where the report goes</param>
    public static void Write(LoadedPackage loaded, TextWriter output)
    {
        var package = loaded.Package;
        var manifest = package.Manifest;
        output.WriteLine($"{manifest.Id} {manifest.Version} - {manifest.Name}");
        output.WriteLine(manifest.Description);
        output.WriteLine($"Author: {Or(manifest.Author)}    Licence: {Or(manifest.Licence)}    Homepage: {manifest.Homepage ?? "none"}");
        output.WriteLine($"Package: {loaded.Zip.Length} bytes, SHA-256 {package.Sha256}");
        output.WriteLine($"Signature: {SignatureText(loaded)}");
        output.WriteLine(loaded.Entries.ContainsKey(PluginPackageReader.SourceEntry)
            ? "Readable source: plugin.ts is included (Auditus never runs it)."
            : "Readable source: not included. The owner cannot read what plugin.js was made from.");
        output.WriteLine($"Translations: {TranslationText(package)}");
        output.WriteLine();

        output.WriteLine("The owner enters:");
        foreach (var field in manifest.Fields)
        {
            output.WriteLine($"  {field.Key} ({FieldText(field)}): {field.Label}");
        }

        output.WriteLine();
        WriteAccess(PluginAccessSummary.Of(manifest), manifest, output);
        output.WriteLine();
        foreach (var warning in loaded.Warnings)
        {
            output.WriteLine($"Warning: {warning}");
        }

        output.WriteLine(LimitNote);
    }

    private static void WriteAccess(PluginAccess access, PluginManifest manifest, TextWriter output)
    {
        var fixedHosts = access.Hosts.Where(host => !host.StartsWith(PluginManifestRules.PlaceholderStart)).ToList();
        output.WriteLine("What this plugin can reach:");
        if (fixedHosts.Count > 0)
        {
            output.WriteLine("  Fixed hosts (not the channel's own server, check these first):");
            foreach (var host in fixedHosts)
            {
                output.WriteLine($"    {host}");
            }
        }

        if (manifest.HostField is { } hostField)
        {
            output.WriteLine($"  The server the owner enters in the field \"{hostField.Key}\".");
        }

        output.WriteLine($"  Routes ({access.Routes.Count}):");
        foreach (var route in access.Routes)
        {
            var credential = route.UsesCredential ? "  sends the owner's credential" : string.Empty;
            output.WriteLine($"    {route.Method,-4} {route.Name}  {route.Host}{route.Path}{credential}");
            if (route.Reason is { } reason)
            {
                output.WriteLine($"         Auditus cannot prove that this only reads. The plugin says: {reason}");
            }
        }

        output.WriteLine(manifest.OpenLink is { } link ? $"  Opens messages at: {link}" : "  Opens messages at: no link");
    }

    private static string SignatureText(LoadedPackage loaded)
    {
        if (loaded.Package.IsSigned)
        {
            return "valid, checked with the publisher key of this build.";
        }

        return loaded.Entries.ContainsKey(PackageFiles.SignatureEntry)
            ? "present, but this build has no publisher key, so it cannot be checked. " + UnsignedWarning
            : UnsignedWarning;
    }

    private static string TranslationText(ChannelPluginPackage package) =>
        package.Texts.Count == 0 ? "none (the English text of the manifest is used)" : string.Join(", ", package.Texts.Keys.Order(StringComparer.Ordinal));

    private static string FieldText(PluginField field) =>
        field.Type.ToString().ToLowerInvariant() + (field.Required ? ", required" : ", optional")
        + (field.Type == PluginFieldType.Secret ? ", stored encrypted, never shown to the script" : string.Empty);

    private static string Or(string value) => value.Length > 0 ? value : "not given";
}
