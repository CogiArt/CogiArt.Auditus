// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Mvc;

namespace CogiArt.Auditus.Api.Presentation.Vault;

/// <summary>Marks the device routes whose extension must be new enough (<see cref="VaultExtensionVersionFilter"/>).</summary>
public sealed class VaultExtensionVersionAttribute() : TypeFilterAttribute(typeof(VaultExtensionVersionFilter));
