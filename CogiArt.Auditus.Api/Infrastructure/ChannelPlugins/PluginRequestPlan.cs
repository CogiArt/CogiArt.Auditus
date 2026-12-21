// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Http.Headers;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;
using CogiArt.Auditus.Api.Infrastructure.Network;

namespace CogiArt.Auditus.Api.Infrastructure.ChannelPlugins;

/// <summary>
/// One checked request of a plugin, ready to send: host, path and query, the JSON body of a POST, the credential and the allow-list
/// of exactly this route. A class and not a record, so no string form can show the body or the credential.
/// </summary>
internal sealed class PluginRequestPlan(
    PluginRouteMethod method, string host, string pathAndQuery, byte[]? body, AuthenticationHeaderValue? authorization,
    KeyValuePair<string, string>? header, ReadOnlyHttpAllowList allowList)
{
    internal PluginRouteMethod Method { get; } = method;

    internal string Host { get; } = host;

    internal string PathAndQuery { get; } = pathAndQuery;

    internal byte[]? Body { get; } = body;

    internal AuthenticationHeaderValue? Authorization { get; } = authorization;

    internal KeyValuePair<string, string>? Header { get; } = header;

    internal ReadOnlyHttpAllowList AllowList { get; } = allowList;
}
