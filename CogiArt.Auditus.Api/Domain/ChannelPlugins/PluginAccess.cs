// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.ChannelPlugins;

/// <summary>
/// Everything a plugin may reach: its hosts (fixed hosts and the host field as <c>{key}</c>) and its routes.
/// </summary>
/// <param name="Hosts">The distinct hosts, in manifest order</param>
/// <param name="Routes">Every route</param>
public sealed record PluginAccess(IReadOnlyList<string> Hosts, IReadOnlyList<PluginRouteAccess> Routes)
{
    /// <summary>
    /// The POST routes; Auditus cannot prove that they only read.
    /// </summary>
    public IReadOnlyList<PluginRouteAccess> PostRoutes => Routes.Where(route => route.Method == PluginAccessSummary.PostWord).ToList();
}
