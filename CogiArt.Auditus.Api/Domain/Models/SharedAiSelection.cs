// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Domain.Models;

/// <summary>
/// The owner's choice to use one model of the other app, at most one row. No row means the own providers. The row holds what the owner
/// confirmed (link, provider, address, model) and the protected key; a paused choice keeps no key and is never replaced by the own
/// providers by itself.
/// </summary>
public class SharedAiSelection
{
    public int Id { get; set; }

    public Guid LinkId { get; set; }

    [MaxLength(FieldLimits.ProviderIdLength)]
    public string ProviderId { get; set; } = string.Empty;

    [MaxLength(FieldLimits.NameLength)]
    public string ProviderName { get; set; } = string.Empty;

    [MaxLength(FieldLimits.UrlLength)]
    public string BaseUrl { get; set; } = string.Empty;

    [MaxLength(FieldLimits.ApiVersionLength)]
    public string? ApiVersion { get; set; }

    public bool RequiresApiKey { get; set; }

    [MaxLength(FieldLimits.SecretLength)]
    public string? ProtectedApiKey { get; set; }

    [MaxLength(FieldLimits.ModelIdLength)]
    public string ModelId { get; set; } = string.Empty;

    [MaxLength(FieldLimits.NameLength)]
    public string ModelName { get; set; } = string.Empty;

    [MaxLength(FieldLimits.ModelIdLength)]
    public string ApiModelId { get; set; } = string.Empty;

    public SharedAiPause Pause { get; set; }

    public DateTime ChangedUtc { get; set; }

    /// <summary>When the other app last confirmed the choice as it is.</summary>
    public DateTime ConfirmedUtc { get; set; }

    /// <summary>A new random value with every write, so a check that runs beside an owner's decision writes nothing.</summary>
    public Guid Stamp { get; set; }
}
