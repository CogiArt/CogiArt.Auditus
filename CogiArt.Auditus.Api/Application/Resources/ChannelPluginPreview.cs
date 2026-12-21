// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.ChannelPlugins;

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// What an install preview shows of a package before anything is stored (design section 5).
/// </summary>
/// <param name="Id">The plugin id</param>
/// <param name="Version">The version of the package</param>
/// <param name="Name">The name in the asked language</param>
/// <param name="Description">The description in the asked language</param>
/// <param name="Author">The author</param>
/// <param name="Homepage">The homepage, or null</param>
/// <param name="Signed">True when a known publisher signed the package</param>
/// <param name="Sha256">The hex SHA-256 of the bytes; the install must name it</param>
/// <param name="InstalledVersion">The installed version of the same plugin, or null for a new one</param>
/// <param name="Fields">The values an account of the plugin asks for, as the plugin list shows them: text and host values reach the
/// script, secret values never do</param>
/// <param name="Access">Everything the package may reach</param>
/// <param name="NewAccess">What an update adds to the installed access, or null for a new plugin</param>
/// <param name="InstalledSha256">The hex SHA-256 of the installed package, or null; the install must name it again</param>
/// <param name="IsDowngrade">True when the package is older than the installed version (compared numerically); the install is allowed (a way back from a
/// broken update) and keeps the enabled switch, the preview only says so</param>
public sealed record ChannelPluginPreview(
    string Id, string Version, string Name, string Description, string Author, string? Homepage, bool Signed, string Sha256,
    string? InstalledVersion, IReadOnlyList<ChannelPluginFieldSummary> Fields, PluginAccess Access, PluginAccessChange? NewAccess, string? InstalledSha256, bool IsDowngrade);
