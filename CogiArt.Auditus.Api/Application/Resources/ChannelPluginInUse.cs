// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// The body of a refused removal: how many accounts still use the plugin.
/// </summary>
/// <param name="Accounts">The account count</param>
public sealed record ChannelPluginInUse(int Accounts);
