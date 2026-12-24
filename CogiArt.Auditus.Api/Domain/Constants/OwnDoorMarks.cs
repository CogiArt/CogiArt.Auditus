// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Constants;

/// <summary>
/// The values of <c>owner_account.own_door_mark</c> that the reset tells apart. Every value closes the own door; only
/// <see cref="AtHouse"/> lets the reset end the accesses, every other one refuses it.
/// </summary>
public static class OwnDoorMarks
{
    public const string MoveRunning = "move-running";
    public const string AtHouse = "at-house";
}
