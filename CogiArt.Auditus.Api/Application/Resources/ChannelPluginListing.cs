// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// One installed channel plugin for the plugin list, with its package (the list reads description, author, fields and access from
/// its manifest) and the number of accounts that use it.
/// </summary>
/// <param name="Plugin">The stored plugin, package included</param>
/// <param name="Accounts">How many source accounts use the plugin</param>
public sealed record ChannelPluginListing(ChannelPlugin Plugin, int Accounts);
