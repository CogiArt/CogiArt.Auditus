// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Enums;

/// <summary>
/// How the owner's rename of a paired browser ended.
/// </summary>
public enum RenameVaultDeviceResult
{
    Renamed,
    LabelInvalid,
    NotFound,
}
