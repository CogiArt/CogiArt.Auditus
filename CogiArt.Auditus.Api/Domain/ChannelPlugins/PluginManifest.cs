// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.ChannelPlugins;

/// <summary>
/// The validated manifest of a channel plugin (design section 2).
/// </summary>
/// <param name="Id">The plugin id</param>
/// <param name="Version">X.Y.Z</param>
/// <param name="Name">Plain-text name</param>
/// <param name="Description">Plain-text description, may be empty</param>
/// <param name="Author">Plain-text author, may be empty</param>
/// <param name="Homepage">An https address, or null</param>
/// <param name="Licence">The licence the author names, may be empty</param>
/// <param name="MinAuditusApi">The lowest script API the plugin needs</param>
/// <param name="Fields">The account fields</param>
/// <param name="Routes">The named routes</param>
/// <param name="Auth">The auth rules by name</param>
/// <param name="OpenLink">The template of a link to the original message, or null</param>
public sealed record PluginManifest(
    string Id, string Version, string Name, string Description, string Author, string? Homepage, string Licence, int MinAuditusApi,
    IReadOnlyList<PluginField> Fields, IReadOnlyList<PluginRoute> Routes, IReadOnlyDictionary<string, PluginAuth> Auth, string? OpenLink)
{
    /// <summary>
    /// The fixed host of <see cref="OpenLink"/>, or null when there is no link or its host is the host field.
    /// </summary>
    public string? OpenLinkHost => OpenLink is { } link ? PluginOpenLink.FixedHostOf(link) : null;

    /// <summary>
    /// The host field, or null.
    /// </summary>
    public PluginField? HostField => Fields.FirstOrDefault(candidate => candidate.Type == PluginFieldType.Host);
}
