// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>
/// Brings the marker file on the server and the stored owner row together at the start, before anything asks for the sign-in. The file is
/// the later word: when it names a move the row does not know as done (a stop between the two, or a restored older backup), the same
/// step as on the command line hands the sign-in over now. A number that is used up counts as no file. A damaged file is never taken for
/// a missing one: with an open own door the start stops, with a closed one it goes on closed. The same holds while this release opens no
/// session with an emergency link: then nothing is handed over, and the own door is never opened from here.
/// </summary>
/// <param name="move">Reads where the sign-in stands and hands it over</param>
/// <param name="check">Tells whether this release opens a session with an emergency link; the other app is not asked</param>
/// <param name="time">The moment of the hand-over</param>
/// <param name="logger">Says what was found and done; never a credential</param>
/// <param name="markerPath">The marker file; null where this platform has none</param>
public sealed class SignInAtHouseStartCheck(
    IOwnerMove move, SignInHandOverCheck check, TimeProvider time, ILogger<SignInAtHouseStartCheck> logger, string? markerPath)
{
    public const string NoEmergencyLinkProblem =
        "The marker file says that another app handles the sign-in of this installation, but the stored data does not say so yet, and this version opens no session with an emergency link. The sign-in is not handed over, because the owner could be locked out while that app does not answer. To go on, take the sign-in back on the server: auditus-owner --move-back --confirm.";

    private const string NoStartNotice = " This version does not start.";

    public const string NotHandedOverProblem =
        "The marker file says that another app handles the sign-in of this installation, but the stored data could not be brought to that state (there is no owner account, or the data changed meanwhile). This version does not start: restore a backup, or take the sign-in back on the server.";

    public const string UnreadableProblem =
        "The marker file that says whether another app handles the sign-in exists but cannot be read or names no move, and the stored data does not close the own sign-in. This version does not start: restore the file, or take the sign-in back on the server.";

    /// <exception cref="InvalidOperationException">The marker file exists and the own door would be open all the same</exception>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        if (markerPath is null)
        {
            return;
        }

        var marker = MoveMarkerReader.Read(markerPath);
        var state = await move.ReadStateAsync(cancellationToken);
        switch (state.Phase)
        {
            case OwnerMovePhase.None:
                await StartFromOpenDoorAsync(marker, cancellationToken);
                break;
            case OwnerMovePhase.Running when marker.Number is { } named && named == state.Number:
                await HandOverAsync(named, isDoorOpen: false, cancellationToken);
                break;
            case OwnerMovePhase.Running:
                logger.LogWarning(
                    "The sign-in is being moved to another app and stays closed; the marker file is {MarkerState} and does not name this move",
                    marker.State);
                break;
            case OwnerMovePhase.Moved when marker.Number != state.Number:
                logger.LogWarning(
                    "Another app handles the sign-in, but the marker file is {MarkerState} and does not name this move", marker.State);
                break;
            case OwnerMovePhase.Moved:
                break;
            default:
                logger.LogWarning("The own sign-in is closed by a mark this version does not know; the marker file is {MarkerState}", marker.State);
                break;
        }
    }

    private async Task StartFromOpenDoorAsync(MoveMarker marker, CancellationToken cancellationToken)
    {
        if (marker.State == MoveMarkerState.Absent)
        {
            return;
        }

        if (marker.Number is not { } named)
        {
            throw new InvalidOperationException(UnreadableProblem);
        }

        if (await move.IsUsedAsync(named, cancellationToken))
        {
            logger.LogWarning("The marker file names a move that was ended or taken back; it is ignored and can be deleted");
            return;
        }

        await HandOverAsync(named, isDoorOpen: true, cancellationToken);
    }

    private async Task HandOverAsync(Guid number, bool isDoorOpen, CancellationToken cancellationToken)
    {
        switch (await move.CatchUpAsync(number, check, time.GetUtcNow().UtcDateTime, cancellationToken))
        {
            case OwnerMoveHandOver.Done:
                logger.LogWarning("The marker file names a move the stored data did not know as done; the sign-in was handed over now");
                break;
            case OwnerMoveHandOver.NoEmergencyLink when isDoorOpen:
                throw new InvalidOperationException(NoEmergencyLinkProblem + NoStartNotice);
            case OwnerMoveHandOver.NoEmergencyLink:
                logger.LogError("The sign-in stays closed. {Problem}", NoEmergencyLinkProblem);
                break;
            default:
                throw new InvalidOperationException(NotHandedOverProblem);
        }
    }
}
