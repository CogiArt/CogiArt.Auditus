// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.ChannelPlugins;

/// <summary>
/// Builds the access summary of a manifest and compares two manifests (design sections 4 and 5): what an update newly reaches, and
/// which fields of the installed version it drops or retypes (such an update is refused while an account uses the field).
/// A route is the same route when name, method, host and path are equal; it newly uses a secret when the installed version's same
/// route sent none or sent it another way (another auth name, secret field, type, header, prefix, user field or body key); it is
/// widened when it allows a query or body key the installed version's same route did not.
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
            candidate.Routes.Where(route => route.Method == PluginRouteMethod.Post && !installed.Routes.Any(old => SameRoute(old, route)))
                .Select(route => route.Name)
                .ToList(),
            candidate.Routes.Where(route => CredentialOf(candidate, route) is { } credential
                    && !installed.Routes.Any(old => SameRoute(old, route) && CredentialOf(installed, old) == credential))
                .Select(route => route.Name)
                .ToList(),
            candidate.Routes.Where(route => installed.Routes.FirstOrDefault(old => SameRoute(old, route)) is { } old
                    && (route.Query.Except(old.Query, StringComparer.Ordinal).Any() || route.Body.Except(old.Body, StringComparer.Ordinal).Any()))
                .Select(route => route.Name)
                .ToList());
    }

    private static PluginAuth? CredentialOf(PluginManifest manifest, PluginRoute route) =>
        route.Auth is { } name && manifest.Auth.TryGetValue(name, out var auth) ? auth : null;

    private static bool SameRoute(PluginRoute left, PluginRoute right) =>
        left.Name == right.Name && left.Method == right.Method && left.Host == right.Host && left.Path == right.Path;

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

}
