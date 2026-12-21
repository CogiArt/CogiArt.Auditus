// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.ChannelPlugins;

/// <summary>
/// Who the account is on the channel, as the script's <c>check</c> answered.
/// </summary>
/// <param name="UserId">The user id on the channel (safe characters only)</param>
/// <param name="UserName">The cleaned user name</param>
public sealed record PluginAccountIdentity(string UserId, string UserName);
