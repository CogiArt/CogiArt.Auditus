// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Core;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Preferences;

/// <summary>
/// Names the owner whose display preferences the Klacks.Common preferences area reads and writes: the one owner of the installation
/// (<see cref="SingleRowIds.OwnerAccount"/>). With several members per installation the id must come from the session instead.
/// </summary>
public sealed class DistillOwnerId : ICurrentOwnerId
{
    public int Value => SingleRowIds.OwnerAccount;
}
