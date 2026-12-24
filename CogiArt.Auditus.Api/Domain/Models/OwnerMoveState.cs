// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Domain.Models;

/// <summary>
/// Where the sign-in stands, as the owner row says it.
/// </summary>
/// <param name="Phase">The phase</param>
/// <param name="Number">The number of the move; null while none runs and none is done</param>
public sealed record OwnerMoveState(OwnerMovePhase Phase, Guid? Number);
