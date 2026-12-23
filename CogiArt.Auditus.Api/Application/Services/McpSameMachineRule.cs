// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>
/// Which request counts as coming from the same server in the internet mode (fail closed). Both must hold: the request arrived over the
/// proxy's unix domain socket, and the client address the proxy reported is loopback (<c>127.0.0.0/8</c>, <c>::1</c> or an IPv4-mapped
/// loopback). A request without an address, or with a loopback address that no proxy reported, is not admitted.
/// </summary>
public static class McpSameMachineRule
{
    /// <param name="arrivedOverProxySocket">True when the connection is the unix socket of the proxy</param>
    /// <param name="client">The client address after the forwarded headers were applied</param>
    public static bool Admits(bool arrivedOverProxySocket, IPAddress? client) =>
        arrivedOverProxySocket
        && client is not null
        && IPAddress.IsLoopback(client.IsIPv4MappedToIPv6 ? client.MapToIPv4() : client);
}
