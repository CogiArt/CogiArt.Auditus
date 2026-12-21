// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Application.Resources;

public sealed class AuditusSettingsInput
{
    [Required]
    [MaxLength(FieldLimits.LanguageLength)]
    [RegularExpression(DistillerDefaults.NoteLanguagePattern)]
    public string NoteLanguage { get; set; } = string.Empty;

    [Required]
    [Range(AuditusSettingLimits.MinDailyTokenBudget, AuditusSettingLimits.MaxDailyTokenBudget)]
    public int? DailyTokenBudget { get; set; }

    [EnumDataType(typeof(StartGreetingMode))]
    public StartGreetingMode? StartGreeting { get; set; }
}
