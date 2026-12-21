// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using CogiArt.Auditus.Api.Domain.Constants;

namespace CogiArt.Auditus.Api.Domain.Models;

/// <summary>
/// A paired browser extension in <c>vault_device</c>. Only the lower-case hex SHA-256 of its device token is stored
/// (<see cref="TokenHash"/>); the device is bound to the extension origin seen at pairing (<see cref="Origin"/>) and is refused once
/// <see cref="RevokedUtc"/> is set. <see cref="Name"/> is the browser line the extension sent at pairing, <see cref="Label"/> the owner's
/// name for the computer (null until given), <see cref="Os"/> and <see cref="Arch"/> the platform the extension reported (null when
/// unknown or paired by an older extension), <see cref="ExtensionVersion"/> the last well-formed extension version it sent on a device
/// request (null until one was seen). The string form names the type only.
/// </summary>
public class VaultDevice
{
    public Guid Id { get; set; }

    [MaxLength(VaultDefaults.DeviceNameLength)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(VaultDefaults.DeviceLabelLength)]
    public string? Label { get; set; }

    [MaxLength(VaultDefaults.DevicePlatformLength)]
    public string? Os { get; set; }

    [MaxLength(VaultDefaults.DevicePlatformLength)]
    public string? Arch { get; set; }

    [MaxLength(VaultDefaults.TokenHashLength)]
    public string TokenHash { get; set; } = string.Empty;

    [MaxLength(VaultDefaults.ExtensionOriginLength)]
    public string Origin { get; set; } = string.Empty;

    public DateTime CreatedUtc { get; set; }

    public DateTime? LastUsedUtc { get; set; }

    public DateTime? RevokedUtc { get; set; }

    [MaxLength(VaultExtensionVersions.MaxLength)]
    public string? ExtensionVersion { get; set; }

    public override string ToString() => nameof(VaultDevice);
}
