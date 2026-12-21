// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Domain.Constants;

namespace CogiArt.Auditus.Api.Application.Resources;

public sealed class LlmModelInput
{
    [Required]
    [MaxLength(FieldLimits.ModelIdLength)]
    [RegularExpression(LlmModelIdRules.AddressablePattern)]
    public string ModelId { get; set; } = string.Empty;

    [Required]
    [MaxLength(FieldLimits.NameLength)]
    public string ModelName { get; set; } = string.Empty;

    [Required]
    [MaxLength(FieldLimits.ModelIdLength)]
    public string ApiModelId { get; set; } = string.Empty;

    [Required]
    [MaxLength(FieldLimits.ProviderIdLength)]
    public string ProviderId { get; set; } = string.Empty;
}
