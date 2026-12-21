// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using CogiArt.Auditus.Api.Domain.Constants;

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// What the extension sends to pair: the code the owner typed (any case, with or without the group separator; the handler normalises
/// it), the name of the browser (trimmed by the handler: one to sixty characters without a control or format character), optionally the
/// owner's label for the computer (one to forty such characters; empty means none) and the platform from
/// <c>chrome.runtime.getPlatformInfo()</c> (an unlisted value is stored as unknown). An older extension sends neither label nor platform.
/// </summary>
public sealed class VaultPairInput
{
    [Required]
    [MaxLength(VaultDefaults.PairingCodeInputLength)]
    public string Code { get; set; } = string.Empty;

    [Required]
    [MaxLength(VaultDefaults.DeviceNameLength)]
    public string DeviceName { get; set; } = string.Empty;

    [MaxLength(VaultDefaults.DeviceLabelLength)]
    public string? Label { get; set; }

    [MaxLength(VaultDefaults.DevicePlatformLength)]
    public string? Os { get; set; }

    [MaxLength(VaultDefaults.DevicePlatformLength)]
    public string? Arch { get; set; }
}
