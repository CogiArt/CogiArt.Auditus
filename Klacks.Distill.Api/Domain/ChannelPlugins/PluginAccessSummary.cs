// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.ChannelPlugins;

/// <summary>
/// Builds the access summary of a manifest and compares two manifests (design sections 4 and 5): what an update newly reaches, and
/// which fields of the installed version it drops or retypes (such an update is refused while an account uses the field).
/// A route is the same route when name, method, host and path are equal.
/// </summary>
public static class PluginAccessSummary
{
    public const string GetWord = "GET";
    public const string PostWord = "POST";

    /// <summary>
    /// The access of a manifest.
    /// </summary>
    /// <param name="manifest">The manifest</param>
    public static PluginAccess Of(PluginManifest manifest) =>
        new(
            manifest.Routes.Select(route => route.Host).Distinct(StringComparer.Ordinal).ToList(),
            manifest.Routes.Select(route => new PluginRouteAccess(
                    route.Name, MethodWord(route.Method), route.Host, route.Path, route.Reason, route.Auth is not null))
                .ToList());

    /// <summary>
    /// What <paramref name="candidate"/> reaches beyond <paramref name="installed"/>.
    /// </summary>
    /// <param name="installed">The manifest of the installed version</param>
    /// <param name="candidate">The manifest of the update</param>
    public static PluginAccessChange Compare(PluginManifest installed, PluginManifest candidate)
    {
        var before = Of(installed);
        var after = Of(candidate);
        return new PluginAccessChange(
            after.Hosts.Except(before.Hosts, StringComparer.Ordinal).ToList(),
            after.PostRoutes.Where(route => !before.Routes.Any(old => SameRoute(old, route))).Select(route => route.Name).ToList(),
            after.Routes.Where(route => route.UsesCredential && !before.Routes.Any(old => SameRoute(old, route) && old.UsesCredential))
                .Select(route => route.Name)
                .ToList());
    }

    /// <summary>
    /// The keys of fields of <paramref name="installed"/> that <paramref name="candidate"/> drops or gives another type.
    /// </summary>
    /// <param name="installed">The manifest of the installed version</param>
    /// <param name="candidate">The manifest of the update</param>
    public static IReadOnlyList<string> DroppedOrRetypedFields(PluginManifest installed, PluginManifest candidate) =>
        installed.Fields
            .Where(field => !candidate.Fields.Any(other => other.Key == field.Key && other.Type == field.Type))
            .Select(field => field.Key)
            .ToList();

    private static string MethodWord(PluginRouteMethod method) => method == PluginRouteMethod.Post ? PostWord : GetWord;

    private static bool SameRoute(PluginRouteAccess left, PluginRouteAccess right) =>
        left.Name == right.Name && left.Method == right.Method && left.Host == right.Host && left.Path == right.Path;
}
