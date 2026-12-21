// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using CogiArt.Auditus.Api.Domain.Constants;

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// The owner's new label for a paired browser (trimmed by the handler: one to forty characters without a control or format character).
/// </summary>
public sealed class VaultDeviceLabelInput
{
    [Required]
    [MaxLength(VaultDefaults.DeviceLabelLength)]
    public string Label { get; set; } = string.Empty;
}
