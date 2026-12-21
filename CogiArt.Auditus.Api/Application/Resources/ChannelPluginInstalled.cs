// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// The plugin an install or update stored.
/// </summary>
/// <param name="Id">The plugin id</param>
/// <param name="Version">The stored version</param>
public sealed record ChannelPluginInstalled(string Id, string Version);
