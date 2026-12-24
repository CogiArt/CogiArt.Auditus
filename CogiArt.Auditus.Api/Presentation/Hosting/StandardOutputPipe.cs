// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Presentation.Hosting;

/// <summary>
/// Whether standard output is an anonymous pipe, so a secret written to it reaches one program and no file, terminal or journal. Linux
/// only: on every other system the answer is no.
/// </summary>
public static class StandardOutputPipe
{
    private const string Descriptor = "/proc/self/fd/1";
    private const string PipeTarget = "pipe:[";

    public static bool IsPipe() => OperatingSystem.IsLinux() && IsPipe(Descriptor);

    /// <param name="descriptor">The entry of a file descriptor below <c>/proc</c></param>
    internal static bool IsPipe(string descriptor)
    {
        try
        {
            return new FileInfo(descriptor).LinkTarget?.StartsWith(PipeTarget, StringComparison.Ordinal) == true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
