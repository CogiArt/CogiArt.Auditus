// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// The new values of the secret fields of a channel plugin account, by key. The string form shows no value.
/// </summary>
public sealed class PluginSecretInput
{
    [Required]
    [MaxLength(ChannelPluginLimits.MaxFields)]
    public Dictionary<string, string> Values { get; set; } = [];
}
