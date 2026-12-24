// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Domain.Models;

/// <summary>
/// The number of a move of the sign-in that is used up, in <c>owner_move_used</c>: a marker file that names it never switches this
/// installation again. No foreign key to the owner row, because the row goes when the sign-in is taken back and the number must stay.
/// </summary>
public class OwnerMoveUsed
{
    [Key]
    public Guid Number { get; set; }

    public DateTime UsedUtc { get; set; }

    public OwnerMoveEnd Reason { get; set; }
}
