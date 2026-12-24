// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>
/// Brings the marker file on the server and the stored owner row together at the start, before anything asks for the sign-in. The file is
/// the later word: when it names a move the row does not know as done (a stop between the two, or a restored older backup), the same
/// step as on the command line hands the sign-in over now. A number that is used up counts as no file. A damaged file is never taken for
/// a missing one: with an open own door the start stops, with a closed one it goes on closed.
/// </summary>
/// <param name="move">Reads where the sign-in stands and hands it over</param>
/// <param name="time">The moment of the hand-over</param>
/// <param name="logger">Says what was found and done; never a credential</param>
/// <param name="markerPath">The marker file; null where this platform has none</param>
public sealed class SignInAtHouseStartCheck(
    IOwnerMove move, TimeProvider time, ILogger<SignInAtHouseStartCheck> logger, string? markerPath)
{
    public const string NotHandedOverProblem =
        "The marker file says that another app handles the sign-in of this installation, but the stored data could not be brought to that state (there is no owner account, or the data changed meanwhile). This version does not start: restore a backup, or take the sign-in back on the server.";

    public const string UnreadableProblem =
        "The marker file that says whether another app handles the sign-in exists but cannot be read or names no move, and the stored data does not close the own sign-in. This version does not start: restore the file, or take the sign-in back on the server.";

    /// <exception cref="InvalidOperationException">The marker file exists and the stored data does not agree with it</exception>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        if (MoveMarkerReader.Read(markerPath).State == MoveMarkerState.Absent
            || (await move.ReadStateAsync(cancellationToken)).Phase != OwnerMovePhase.None)
        {
            return;
        }

        logger.LogWarning("The marker file and the stored data do not agree at {Moment}", time.GetUtcNow());
        throw new InvalidOperationException(NotHandedOverProblem);
    }
}
