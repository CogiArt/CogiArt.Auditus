// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.ChannelPlugins;

/// <summary>
/// What one route may reach, as the install preview shows it.
/// </summary>
/// <param name="Name">The route name</param>
/// <param name="Method">GET or POST</param>
/// <param name="Host">The fixed host, or <c>{key}</c> of the host field</param>
/// <param name="Path">The path template</param>
/// <param name="Reason">Why a POST route reads by POST; null for GET</param>
/// <param name="UsesCredential">True when the host puts a secret into this route's requests</param>
public sealed record PluginRouteAccess(string Name, string Method, string Host, string Path, string? Reason, bool UsesCredential);
