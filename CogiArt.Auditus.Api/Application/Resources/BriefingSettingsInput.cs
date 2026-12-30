// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using CogiArt.Auditus.Api.Application.Constants;

namespace CogiArt.Auditus.Api.Application.Resources;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class BriefingSettingsInput
{
    [Required]
    public bool? SentenceEnabled { get; set; }

    [Required]
    [Range(BriefingDefaults.MinPauseHours, BriefingDefaults.MaxPauseHours)]
    public int? PauseHours { get; set; }
}
