// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using CogiArt.Auditus.Api.Application.Validation;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;
using CogiArt.Auditus.Api.Domain.Constants;

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// The body of a new channel plugin account: the plugin, the field values by key (secret ones included; they are accepted, never
/// returned) and the usual display choices. The account is always stored notify-only. The string form shows no value.
/// </summary>
public sealed class PluginAccountInput
{
    [Required]
    [MaxLength(ChannelPluginColumnLimits.IdLength)]
    public string PluginId { get; set; } = string.Empty;

    [MaxLength(FieldLimits.NameLength)]
    public string? DisplayName { get; set; }

    [AccountIconKey]
    public string? IconKey { get; set; }

    public bool NotifyPreviewEnabled { get; set; } = true;

    public bool IncludeBotMessages { get; set; } = true;

    [Required]
    [MaxLength(ChannelPluginLimits.MaxFields)]
    public Dictionary<string, string> Values { get; set; } = [];
}
