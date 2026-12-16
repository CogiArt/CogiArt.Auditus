// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Presentation.Vault;

/// <summary>
/// The header the vault extension sends on every request with its manifest version, for example <c>0.2.0</c>.
/// </summary>
public static class VaultExtensionHeaders
{
    public const string Version = "X-Distill-Extension-Version";
}
