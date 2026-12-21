// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.ChannelPlugins;

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// An installed channel plugin as the plugin card shows it (design section 5). A stored package that no longer reads shows its stored
/// id, version and name only, without description, fields or access.
/// </summary>
/// <param name="Id">The plugin id</param>
/// <param name="Version">The installed version</param>
/// <param name="Name">The name in the asked language</param>
/// <param name="Description">The description in the asked language</param>
/// <param name="Author">The author as the manifest names it</param>
/// <param name="Homepage">The https homepage, or null</param>
/// <param name="Signed">True when a known publisher signed the package</param>
/// <param name="Enabled">True when the plugin may run</param>
/// <param name="Accounts">How many accounts use it</param>
/// <param name="OpenLinkHost">The fixed host notes open on, or null</param>
/// <param name="Fields">The account fields</param>
/// <param name="Access">Everything the plugin may reach</param>
public sealed record ChannelPluginSummary(
    string Id, string Version, string Name, string Description, string Author, string? Homepage, bool Signed, bool Enabled, int Accounts,
    string? OpenLinkHost, IReadOnlyList<ChannelPluginFieldSummary> Fields, PluginAccess Access);
