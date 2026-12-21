// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;
using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>
/// Describes channel plugins for the UI: the asked language when the package knows it (else the manifest texts), the fields with their
/// type as a lower-case word, the access, the install preview and the row Auditus stores for a package.
/// </summary>
public static class ChannelPluginDescriptions
{
    /// <param name="language">The asked language</param>
    public static string? LanguageOf(string? language) =>
        language is not null && PluginPackageReader.Languages.Contains(language) ? language : null;

    /// <param name="plugin">The stored plugin</param>
    /// <param name="package">Its read package, or null when it no longer reads</param>
    /// <param name="accounts">How many accounts use it</param>
    /// <param name="language">The asked language</param>
    public static ChannelPluginSummary Summary(ChannelPlugin plugin, ChannelPluginPackage? package, int accounts, string? language)
    {
        if (package is null)
        {
            return new ChannelPluginSummary(
                plugin.Id, plugin.Version, plugin.Name, string.Empty, string.Empty, null, plugin.IsSigned, plugin.IsEnabled, accounts,
                plugin.OpenLinkHost, [], new PluginAccess([], []));
        }

        var manifest = package.Manifest;
        return new ChannelPluginSummary(
            plugin.Id, plugin.Version, package.NameIn(language), package.DescriptionIn(language), manifest.Author, manifest.Homepage,
            plugin.IsSigned, plugin.IsEnabled, accounts, plugin.OpenLinkHost, FieldsOf(package, language), PluginAccessSummary.Of(manifest));
    }

    /// <param name="package">The read package</param>
    /// <param name="installed">The installed plugin of the same id, or null</param>
    /// <param name="installedPackage">Its read package, or null</param>
    /// <param name="language">The asked language</param>
    public static ChannelPluginPreview Preview(
        ChannelPluginPackage package, ChannelPlugin? installed, ChannelPluginPackage? installedPackage, string? language)
    {
        var manifest = package.Manifest;
        var access = PluginAccessSummary.Of(manifest);
        PluginAccessChange? change = installed is null
            ? null
            : installedPackage is null
                ? new PluginAccessChange(
                    access.Hosts,
                    access.PostRoutes.Select(route => route.Name).ToList(),
                    access.Routes.Where(route => route.UsesCredential).Select(route => route.Name).ToList(),
                    [])
                : PluginAccessSummary.Compare(installedPackage.Manifest, manifest);
        return new ChannelPluginPreview(
            manifest.Id, manifest.Version, package.NameIn(language), package.DescriptionIn(language), manifest.Author, manifest.Homepage,
            package.IsSigned, package.Sha256, installed?.Version, FieldsOf(package, language), access, change, installed?.Sha256,
            installed is not null && IsOlder(manifest.Version, installed.Version));
    }

    /// <param name="package">The read package</param>
    /// <param name="bytes">Its ZIP bytes</param>
    /// <param name="nowUtc">The time of the install or update</param>
    public static ChannelPlugin RowOf(ChannelPluginPackage package, byte[] bytes, DateTime nowUtc)
    {
        var manifest = package.Manifest;
        return new ChannelPlugin
        {
            Id = manifest.Id,
            Version = manifest.Version,
            Name = manifest.Name,
            Package = bytes,
            Sha256 = package.Sha256,
            IsSigned = package.IsSigned,
            OpenLinkHost = manifest.OpenLinkHost,
            OpenLink = manifest.OpenLink,
            HostFieldKey = manifest.HostField?.Key,
            InstalledUtc = nowUtc,
            UpdatedUtc = nowUtc,
        };
    }

    private static List<ChannelPluginFieldSummary> FieldsOf(ChannelPluginPackage package, string? language) =>
        package.FieldsIn(language)
            .Select(field => new ChannelPluginFieldSummary(
                field.Key, field.Type.ToString().ToLowerInvariant(), field.Label, field.Help, field.Required, field.MaxLength ?? ChannelPluginLimits.MaxFieldValueChars))
            .ToList();

    private static bool IsOlder(string version, string installedVersion) =>
        Version.TryParse(version, out var candidate) && Version.TryParse(installedVersion, out var current) && candidate < current;
}
