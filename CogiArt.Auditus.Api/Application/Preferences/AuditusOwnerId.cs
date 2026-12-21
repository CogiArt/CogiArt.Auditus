// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Auditus.Api.Domain.Constants;

namespace CogiArt.Auditus.Api.Application.Preferences;

/// <summary>
/// Names the owner whose display preferences the CogiArt.Common preferences area reads and writes: the one owner of the installation
/// (<see cref="SingleRowIds.OwnerAccount"/>). With several members per installation the id must come from the session instead.
/// </summary>
public sealed class AuditusOwnerId : ICurrentOwnerId
{
    public int Value => SingleRowIds.OwnerAccount;
}
