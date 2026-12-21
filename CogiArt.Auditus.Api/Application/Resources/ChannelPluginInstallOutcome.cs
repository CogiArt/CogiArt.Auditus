// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// The result of an install or update: the stored plugin, or the refusal word, or a conflict with a change made in between.
/// </summary>
/// <param name="Result">What happened</param>
/// <param name="Installed">The stored plugin when installed or updated</param>
/// <param name="Reason">The refusal word when refused</param>
public sealed record ChannelPluginInstallOutcome(ChannelPluginInstallResult Result, ChannelPluginInstalled? Installed, string? Reason);
