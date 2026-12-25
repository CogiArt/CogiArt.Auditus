// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Api.Application.Interfaces;

/// <summary>
/// Self-committing steps that move the sign-in of this installation to another app and back. Every step that changes something locks the
/// owner row first, decides on what it reads under that lock and commits everything or nothing. A step that changed something is one row of
/// the sign-in log, committed with it.
/// </summary>
public interface IOwnerMove
{
    /// <summary>Where the sign-in stands; changes and locks nothing.</summary>
    Task<OwnerMoveState> ReadStateAsync(CancellationToken cancellationToken);

    /// <summary>Whether this number can never switch the installation again; changes nothing.</summary>
    /// <param name="number">The number of a move</param>
    Task<bool> IsUsedAsync(Guid number, CancellationToken cancellationToken);

    /// <summary>
    /// Begins a move: sets the mark and a new number, raises the credential version, deletes the waiting link codes and ends every
    /// session, also one a passkey signed in. Tokens of AI tools, paired browser extensions and connected apps stay. While a move runs already, its number is
    /// answered and nothing changes.
    /// </summary>
    /// <param name="conditions">What was read outside the database before</param>
    /// <param name="check">Whether the owner will get in afterwards; asked before the owner row is locked</param>
    /// <param name="nowUtc">The moment of the beginning</param>
    Task<OwnerMoveBeginning> BeginAsync(
        OwnerMoveConditions conditions, SignInHandOverCheck check, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>What the other app takes over, read in one moment; changes nothing.</summary>
    /// <returns>Null while no move runs</returns>
    Task<RunningOwnerMove?> ReadRunningAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Hands the sign-in over: empties the password, the authenticator and the recovery codes, sets the mark and ends every session. Done
    /// before with this number counts as done, whatever the marker file and the check say. Tokens of AI tools, paired browser extensions,
    /// connected apps and emergency links stay.
    /// </summary>
    /// <param name="number">The number of the running move</param>
    /// <param name="marker">The marker file; it must name the same number</param>
    /// <param name="check">Whether the owner will get in afterwards; asked before the owner row is locked</param>
    /// <param name="nowUtc">The moment, also the revocation time of the sessions</param>
    /// <returns>With every answer but <see cref="OwnerMoveHandOver.Done"/> nothing changed and a running move goes on</returns>
    Task<OwnerMoveHandOver> CommitAsync(
        Guid number, MoveMarker marker, SignInHandOverCheck check, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>
    /// The same change as <see cref="CommitAsync"/> for the start of the application, which finds a marker file: also from an open door,
    /// because a database restored from an older backup does not know that the sign-in moved. The other app is not asked.
    /// </summary>
    /// <param name="number">The number the marker file names</param>
    /// <param name="check">Whether this release opens a session with an emergency link</param>
    /// <param name="nowUtc">The moment, also the revocation time of the sessions</param>
    /// <returns><see cref="OwnerMoveHandOver.NotThisMove"/> when there is no owner, the row carries another mark or number, or the number
    /// is used up; with every answer but <see cref="OwnerMoveHandOver.Done"/> nothing changed</returns>
    Task<OwnerMoveHandOver> CatchUpAsync(Guid number, SignInHandOverCheck check, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Ends a running move without a change of the password, the authenticator and the recovery codes: the number is used up, the mark is
    /// taken away, the credential version raised and the waiting link codes deleted. With an open door there is nothing to do.
    /// </summary>
    /// <param name="number">The number of the running move</param>
    /// <param name="markerPresent">Whether the marker file exists in any form; then nothing is aborted, also with an open door</param>
    /// <param name="nowUtc">The moment the number is used up</param>
    /// <returns>False, and nothing changed, when the file exists, the sign-in has moved or another move runs</returns>
    Task<bool> AbortAsync(Guid number, bool markerPresent, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Takes the sign-in back: uses up the number of the database and the one of the marker file, removes the owner row, lifts every lock,
    /// deletes the waiting link codes, ends the connection to the app that handled the sign-in with every session that came from it, and ends
    /// the emergency links. That app is not told; nobody signs in through it any more. The next start then asks for the setup. Connected
    /// apps and paired browser extensions stay.
    /// With an open door it does so only for a marker file whose number is not used up; a used one means that this was done before.
    /// A file that exists and names no number is refused first, whatever the row says: its number could not be used up, so once it is
    /// readable again the next start would hand the sign-in over that was just taken back.
    /// </summary>
    /// <param name="marker">The marker file</param>
    /// <param name="deleteSetupCode">Deletes the old setup code file before anything changes; false when it cannot be deleted</param>
    /// <param name="nowUtc">The moment written to the log</param>
    Task<OwnerMoveBack> TakeBackAsync(MoveMarker marker, Func<bool> deleteSetupCode, DateTime nowUtc, CancellationToken cancellationToken);
}
