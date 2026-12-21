// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Presentation.Vault;

/// <summary>
/// The authorization policy of the vault's device routes: only the scheme <see cref="VaultDeviceScheme.Name"/>, an authenticated
/// principal and the device-id claim. The owner's session cookie does not count there.
/// </summary>
public static class VaultPolicies
{
    public const string Device = "AuditusVaultDevicePolicy";
}
