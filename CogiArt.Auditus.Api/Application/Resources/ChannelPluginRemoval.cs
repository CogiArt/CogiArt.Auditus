// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// The outcome of removing a channel plugin.
/// </summary>
/// <param name="Result">Removed, not installed, or kept because accounts use it</param>
/// <param name="Accounts">How many accounts use the plugin (0 unless <see cref="ChannelPluginRemoveResult.InUse"/>)</param>
public sealed record ChannelPluginRemoval(ChannelPluginRemoveResult Result, int Accounts);
