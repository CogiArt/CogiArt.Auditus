// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Presentation.Hosting;

/// <summary>
/// Request feature that marks a connection which had no IP address before the forwarded headers were applied: the unix domain socket of
/// the proxy. Only <see cref="DeploymentSetup.UseAuditusForwardedHeaders"/> sets it; no header can.
/// </summary>
public sealed class ProxySocketConnection
{
    public static readonly ProxySocketConnection Instance = new();

    private ProxySocketConnection()
    {
    }
}
