// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Infrastructure.Persistence;

/// <summary>
/// The move of the sign-in in the database: the table <c>owner_move_used</c> with its known reasons, and the rule that a row whose mark
/// says that a move runs or is done also carries the number of that move.
/// </summary>
public static class OwnerMoveTables
{
    public const string UsedTable = "owner_move_used";
    public const string UsedReasonName = "ck_owner_move_used_reason";
    public const string OwnerMoveNumberName = "ck_owner_account_move_number";

    public static string UsedReason { get; } = EnumCheckSql.InRange<OwnerMoveEnd>("reason");

    public static string OwnerMoveNumber { get; } =
        $"own_door_mark IS NULL OR own_door_mark NOT IN ('{OwnDoorMarks.MoveRunning}', '{OwnDoorMarks.AtHouse}') OR move_number IS NOT NULL";
}
