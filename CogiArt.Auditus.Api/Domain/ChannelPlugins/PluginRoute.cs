// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.ChannelPlugins;

/// <summary>
/// One named request a script may make. The host builds the address from it and checks it again on the guarded client.
/// </summary>
/// <param name="Name">The route name the script calls</param>
/// <param name="Method">GET, or POST with a JSON body of declared keys</param>
/// <param name="Host">A fixed public host name, or <c>{key}</c> of the host field</param>
/// <param name="Path">The path template, starting with a slash; a placeholder is one segment with an optional literal suffix</param>
/// <param name="Query">The query keys a GET may carry</param>
/// <param name="Body">The JSON keys a POST may carry</param>
/// <param name="Auth">The key of the auth rule, or null for none</param>
/// <param name="Reason">Why a POST route reads by POST; null for GET</param>
public sealed record PluginRoute(
    string Name, PluginRouteMethod Method, string Host, string Path, IReadOnlyList<string> Query, IReadOnlyList<string> Body,
    string? Auth, string? Reason)
{
    /// <summary>
    /// True when the host is the account's host field and not a fixed host.
    /// </summary>
    public bool UsesHostField => Host.StartsWith(PluginManifestRules.PlaceholderStart);
}
