// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Domain.Models;

/// <summary>
/// The answer to the wish to begin a move: exactly one of the two is set.
/// </summary>
/// <param name="Number">The number of the move that runs now, also when it ran before</param>
/// <param name="Refusal">Why no move began; nothing changed then</param>
public sealed record OwnerMoveBeginning(Guid? Number, OwnerMoveRefusal? Refusal);
