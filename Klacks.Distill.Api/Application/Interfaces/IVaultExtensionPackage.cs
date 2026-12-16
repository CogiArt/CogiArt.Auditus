// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Interfaces;

public interface IVaultExtensionPackage
{
    string? FindPath(VaultExtensionTarget target);
}
