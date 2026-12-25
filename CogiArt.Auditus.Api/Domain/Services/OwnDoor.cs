// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Api.Domain.Services;

/// <summary>
/// The one place that answers whether the own door of the installation is open: the ways with password, authenticator code and recovery
/// code, the changes to them and the first setup. Every one of them asks here before it checks or stores anything. The mark is read with
/// the owner row: no value means open, any value (also an unknown one) means closed, and a row that cannot be read ends the request.
/// A write of a credential carries <see cref="OpenRow"/> in the statement that writes or locks the owner row, so a mark set after the
/// row was read still stops it; so do the opening and the renewal of a session that no passkey proved. Whatever sets the mark raises the
/// credential version in the same statement; the move to another app ends every session with it, also those a passkey signed in. Passkeys are not part of
/// the own door, with one exception: while the sign-in is being moved to another app (<see cref="IsMoving"/>) no passkey opens a session
/// and none is added or removed.
/// To a derived session (<see cref="OwnerAuthMethod.House"/>) the door is always closed: it never changes the own credentials and never
/// proves the owner with them.
/// </summary>
public static class OwnDoor
{
    /// <summary>The one condition for an open door, for a query on the owner row.</summary>
    public static readonly Expression<Func<OwnerAccount, bool>> OpenRow = owner => owner.OwnDoorMark == null;

    /// <summary>The one condition for a sign-in that was handed over, for a query on the owner row. Only this value lets a session in
    /// that came from the other app or from an emergency link.</summary>
    public static readonly Expression<Func<OwnerAccount, bool>> HandedOverRow = owner => owner.OwnDoorMark == OwnDoorMarks.AtHouse;

    private static readonly Func<OwnerAccount, bool> OpenRowInMemory = OpenRow.Compile();

    private static readonly Func<OwnerAccount, bool> HandedOverRowInMemory = HandedOverRow.Compile();

    /// <param name="owner">The stored owner row</param>
    public static bool IsHandedOver(OwnerAccount owner) => HandedOverRowInMemory(owner);

    /// <param name="owner">The stored owner row</param>
    public static bool IsOpen(OwnerAccount owner) => OpenRowInMemory(owner);

    /// <summary>Whether a request of a signed-in session may use the own door.</summary>
    /// <param name="owner">The stored owner row</param>
    /// <param name="sessionAuthMethod">How the session of the request was opened</param>
    public static bool IsOpen(OwnerAccount owner, OwnerAuthMethod sessionAuthMethod) =>
        sessionAuthMethod is not (OwnerAuthMethod.House or OwnerAuthMethod.EmergencyLink) && IsOpen(owner);

    /// <summary>Whether the authenticator app is a way in, so that the last trusted passkey may go: only with the app set up on a row
    /// whose door is open.</summary>
    /// <param name="owner">The stored owner row; null when none exists</param>
    public static bool AppIsWayIn([NotNullWhen(true)] OwnerAccount? owner) => owner is not null && IsOpen(owner) && owner.HasTotp;

    /// <summary>Whether the sign-in is being moved to another app right now (<see cref="OwnDoorMarks.MoveRunning"/>).</summary>
    /// <param name="owner">The stored owner row</param>
    public static bool IsMoving(OwnerAccount owner) => owner.OwnDoorMark == OwnDoorMarks.MoveRunning;

    /// <summary>Whether a new own session may be opened on this row: on an open door every own way, on a closed one only a passkey, and
    /// none while a move runs. A session from the other app or from an emergency link is never an own one
    /// (<see cref="IsHandedOver"/>).</summary>
    /// <param name="owner">The stored owner row</param>
    /// <param name="method">How the sign-in was proved</param>
    public static bool AllowsNewSession(OwnerAccount owner, OwnerAuthMethod method) => method switch
    {
        OwnerAuthMethod.House or OwnerAuthMethod.EmergencyLink => false,
        OwnerAuthMethod.Passkey => IsOpen(owner) || !IsMoving(owner),
        _ => IsOpen(owner),
    };

    /// <summary>The first setup is possible only while there is no owner row, so never once a row carries the mark.</summary>
    /// <param name="owner">The stored owner row; null when none exists</param>
    public static bool AllowsSetup([NotNullWhen(false)] OwnerAccount? owner) => owner is null;
}
