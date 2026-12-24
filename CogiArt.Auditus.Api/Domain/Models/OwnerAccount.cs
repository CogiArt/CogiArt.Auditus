// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using CogiArt.Auditus.Api.Domain.Constants;

namespace CogiArt.Auditus.Api.Domain.Models;

/// <summary>
/// The one owner of the installation. <see cref="PasswordHash"/> is a PBKDF2 hash, never the password. The sessions are rows of
/// <c>owner_session</c> that belong to this row; removing the owner removes them, and its recovery codes (<c>owner_recovery_code</c>) too.
/// The authenticator (login design §7.1): <see cref="ProtectedTotpSecret"/> is the Base32 secret encrypted with the Data Protection key
/// ring, never the secret itself; <see cref="TotpLastStep"/> is the last time step a code was accepted for (a code is never accepted
/// twice); <see cref="TotpEnrolledUtc"/> is set when a code confirmed the set-up. Only a confirmed authenticator counts
/// (<see cref="HasTotp"/>): the three columns are written and cleared together.
/// <see cref="CredentialVersion"/> counts the changes after which a running sign-in starts over (password change, new recovery codes, authenticator switched on or off, passkey
/// removed, also by a cancel of the recovery way, sign out everywhere), from a random start the database draws for each row: a sign-in opens a session only while the number it read with this row is still stored.
/// While <see cref="OwnDoorMark"/> has a value, the own door is closed (<see cref="Services.OwnDoor"/>). <see cref="MoveNumber"/> names the
/// move of the sign-in that set one of the known values (<see cref="OwnDoorMarks"/>); it is no secret.
/// </summary>
public class OwnerAccount
{
    public int Id { get; set; }

    [MaxLength(FieldLimits.PasswordHashLength)]
    public string PasswordHash { get; set; } = string.Empty;

    public DateTime CreatedUtc { get; set; }

    public DateTime PasswordChangedUtc { get; set; }

    public long CredentialVersion { get; set; }

    [MaxLength(FieldLimits.OwnDoorMarkLength)]
    public string? OwnDoorMark { get; set; }

    public Guid? MoveNumber { get; set; }

    [MaxLength(FieldLimits.SecretLength)]
    public string? ProtectedTotpSecret { get; set; }

    public long? TotpLastStep { get; set; }

    public DateTime? TotpEnrolledUtc { get; set; }

    public bool HasTotp => TotpEnrolledUtc is not null && ProtectedTotpSecret is not null;
}
