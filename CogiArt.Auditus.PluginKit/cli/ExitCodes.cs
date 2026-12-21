// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.PluginKit.Cli;

/// <summary>
/// The fixed exit codes of <c>auditus-plugin</c>; they never change meaning.
/// </summary>
public static class ExitCodes
{
    public const int Ok = 0;
    public const int Differences = 1;
    public const int Usage = 2;
    public const int PackageRefused = 3;
    public const int BuildFailed = 4;
    public const int LiveFailed = 5;
    public const int FileProblem = 6;
    public const int SecretProblem = 7;
    public const int Unexpected = 8;
}
