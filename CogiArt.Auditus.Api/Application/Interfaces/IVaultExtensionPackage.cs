// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Application.Interfaces;

public interface IVaultExtensionPackage
{
    string? FindPath(VaultExtensionTarget target);
}
