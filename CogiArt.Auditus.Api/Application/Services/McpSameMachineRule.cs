// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>
/// The second check of which request counts as coming from the same server in the internet mode (fail closed): the client address
/// after the proxy's headers is loopback (<c>127.0.0.0/8</c>, <c>::1</c> or an IPv4-mapped loopback). That the request came over the
/// proxy's unix domain socket is checked by the library in front of it (<c>Mcp.ServerAccess = ThisMachine</c>). A request without an
/// address is not admitted.
/// </summary>
public static class McpSameMachineRule
{
    /// <param name="client">The client address after the forwarded headers were applied</param>
    public static bool Admits(IPAddress? client) =>
        client is not null
        && IPAddress.IsLoopback(client.IsIPv4MappedToIPv6 ? client.MapToIPv4() : client);
}
