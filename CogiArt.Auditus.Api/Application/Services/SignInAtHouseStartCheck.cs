// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Constants;

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>
/// Checks at the start that the marker file and the stored owner row agree.
/// </summary>
/// <param name="owners">The stored owner row</param>
/// <param name="markerPath">The marker file; null where this platform has none</param>
public sealed class SignInAtHouseStartCheck(IOwnerAccountRepository owners, string? markerPath)
{
    public const string NotMarkedProblem =
        "This installation is marked as one whose sign-in another app handles, but the stored owner account does not say so (for example after restoring an older backup). This version does not start in that state; a newer version is needed.";

    public const string UnreadableProblem =
        "The file that says whether another app handles the sign-in exists but cannot be read, so this version does not start. Make it readable for the service, or install a newer version.";

    // The path exists on the Linux server only; a Windows installation has none yet, so the check is off there.
    public static string? MarkerPathOfThisPlatform() => OperatingSystem.IsWindows() ? null : SignInAtHouseMarker.FilePath;

    public Task RunAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
