// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.ChannelPlugins;

/// <summary>
/// What an update adds to the access of the installed version: new hosts, new POST routes, routes that newly use a secret and
/// existing routes that may send new query or body keys.
/// </summary>
/// <param name="Hosts">Hosts the installed version does not reach</param>
/// <param name="PostRoutes">POST routes (by name) the installed version does not have in the same shape</param>
/// <param name="SecretRoutes">Routes (by name) that use a secret where the installed version's same route used none or sent it another way</param>
/// <param name="WidenedRoutes">Routes (by name) whose installed version's same route did not allow some of their query or body keys</param>
public sealed record PluginAccessChange(
    IReadOnlyList<string> Hosts, IReadOnlyList<string> PostRoutes, IReadOnlyList<string> SecretRoutes, IReadOnlyList<string> WidenedRoutes)
{
    public bool IsEmpty => Hosts.Count == 0 && PostRoutes.Count == 0 && SecretRoutes.Count == 0 && WidenedRoutes.Count == 0;
}
