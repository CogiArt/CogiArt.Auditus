// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using CogiArt.Auditus.Api.Application.Constants;

namespace CogiArt.Auditus.Api.Application.Resources;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class PollingSettingsInput
{
    [Required]
    public bool? AutoPollingEnabled { get; set; }

    [Required]
    [Range(AuditusSettingLimits.MinPollIntervalMinutes, AuditusSettingLimits.MaxPollIntervalMinutes)]
    public int? PollIntervalMinutes { get; set; }
}
