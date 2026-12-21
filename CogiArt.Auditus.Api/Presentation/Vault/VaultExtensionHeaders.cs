// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Presentation.Vault;

/// <summary>
/// The header the vault extension sends on every request with its manifest version, for example <c>0.2.1</c>.
/// </summary>
public static class VaultExtensionHeaders
{
    public const string Version = "X-Auditus-Extension-Version";
}
