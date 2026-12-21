// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Enums;

/// <summary>
/// Whether the vault extension that sent a device request is new enough for this server. The name of a member is the refusal word.
/// </summary>
public enum VaultExtensionVersionCheck
{
    Supported,
    ExtensionTooOld,
}
