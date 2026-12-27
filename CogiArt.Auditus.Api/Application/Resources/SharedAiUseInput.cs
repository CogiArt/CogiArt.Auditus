// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using CogiArt.Auditus.Api.Domain.Constants;

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>What the owner confirmed: exactly this model of this provider at this address.</summary>
public sealed class SharedAiUseInput
{
    [Required, MaxLength(FieldLimits.ProviderIdLength)]
    public string ProviderId { get; init; } = string.Empty;

    [Required, MaxLength(FieldLimits.UrlLength)]
    public string Address { get; init; } = string.Empty;

    [Required, MaxLength(FieldLimits.ModelIdLength)]
    public string ModelId { get; init; } = string.Empty;

    [Required, MaxLength(FieldLimits.ModelIdLength)]
    public string ApiModelId { get; init; } = string.Empty;
}
