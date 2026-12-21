// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using CogiArt.Auditus.Api.Domain.Constants;

namespace CogiArt.Auditus.Api.Domain.Models;

/// <summary>
/// An installed channel plugin (design section 4): the package bytes as installed (<see cref="Package"/>, kept in the database so it is
/// in the backup), their hex SHA-256, whether a known publisher signed them, and whether the owner enabled it. <see cref="Name"/> is the
/// untranslated manifest name, shown wherever an account or a note of the plugin is named. <see cref="OpenLinkHost"/> is the fixed host
/// of the manifest's <c>openLink</c>, filled at installation, or null when the manifest has no open link or opens on the account's own
/// host. <see cref="OpenLink"/> is the validated <c>openLink</c> template itself and <see cref="HostFieldKey"/> the key of the manifest's
/// host field (null without one), so a note's link is built without reading the package again. An account refers to its plugin by <see cref="Id"/>; the database refuses to remove a plugin that still has accounts.
/// </summary>
public class ChannelPlugin
{
    [MaxLength(ChannelPluginColumnLimits.IdLength)]
    public string Id { get; set; } = string.Empty;

    [MaxLength(ChannelPluginColumnLimits.VersionLength)]
    public string Version { get; set; } = string.Empty;

    [MaxLength(ChannelPluginColumnLimits.NameLength)]
    public string Name { get; set; } = string.Empty;

    public byte[] Package { get; set; } = [];

    [MaxLength(ChannelPluginColumnLimits.Sha256HexLength)]
    public string Sha256 { get; set; } = string.Empty;

    public bool IsSigned { get; set; }

    public bool IsEnabled { get; set; }

    [MaxLength(FieldLimits.HostLength)]
    public string? OpenLinkHost { get; set; }

    [MaxLength(ChannelPluginColumnLimits.OpenLinkLength)]
    public string? OpenLink { get; set; }

    [MaxLength(ChannelPluginColumnLimits.FieldKeyLength)]
    public string? HostFieldKey { get; set; }

    public DateTime InstalledUtc { get; set; }

    public DateTime UpdatedUtc { get; set; }
}
