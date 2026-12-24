// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Services;

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>
/// Checks at the start that the marker file and the stored owner row agree.
/// </summary>
/// <param name="owners">The stored owner row</param>
/// <param name="markerPath">The marker file; null where this platform has none</param>
public sealed class SignInAtHouseStartCheck(IOwnerAccountRepository owners, string? markerPath)
{
    public const string NotMarkedProblem =
        "This installation is marked as one whose sign-in another app handles, but the stored data does not say so (no owner account, or one without the mark). This version does not start in that state: restore a backup made after the sign-in moved, or install a newer version.";

    public const string UnreadableProblem =
        "The file that says whether another app handles the sign-in exists but cannot be read, so this version does not start. Make it readable for the service, or install a newer version.";

    // The path exists on the Linux server only; a Windows installation has none yet, so the check is off there.
    public static string? MarkerPathOfThisPlatform() => OperatingSystem.IsWindows() ? null : SignInAtHouseMarker.FilePath;

    /// <exception cref="InvalidOperationException">The marker file exists and the owner row is not marked, or the file cannot be read</exception>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        if (markerPath is null || !IsPresent(markerPath))
        {
            return;
        }

        if (await owners.FindAsync(cancellationToken) is { } owner && !OwnDoor.IsOpen(owner))
        {
            return;
        }

        throw new InvalidOperationException(NotMarkedProblem);
    }

    private static bool IsPresent(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            return true;
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return false;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new InvalidOperationException(UnreadableProblem, exception);
        }
    }
}
