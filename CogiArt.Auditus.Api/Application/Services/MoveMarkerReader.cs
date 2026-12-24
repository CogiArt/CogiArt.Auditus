// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>
/// The one place that reads the marker file (<see cref="SignInAtHouseMarker"/>): the number of the move, with or without one line end.
/// Only a path with nothing at it counts as absent; whatever is there and names no number (unreadable, empty, a folder, a link whose
/// target is gone, more text) is invalid, so a damaged file is never taken for a missing one.
/// </summary>
public static class MoveMarkerReader
{
    private const string LineEnd = "\n";
    private const string WindowsLineEnd = "\r\n";
    private const int LongestText = 38;

    /// <summary>The marker file of this platform: the path exists on the Linux server only; a Windows installation has none yet.</summary>
    public static string? PathOfThisPlatform() => OperatingSystem.IsWindows() ? null : SignInAtHouseMarker.FilePath;

    /// <param name="path">The marker file; null where this platform has none</param>
    public static MoveMarker Read(string? path)
    {
        if (path is null)
        {
            return MoveMarker.Absent;
        }

        try
        {
            using var reader = new StreamReader(path, new UTF8Encoding(false), detectEncodingFromByteOrderMarks: false);
            var buffer = new char[LongestText + 1];
            return MoveNumber.TryParse(WithoutLineEnd(new string(buffer, 0, reader.ReadBlock(buffer))), out var number)
                ? MoveMarker.Of(number)
                : MoveMarker.Invalid;
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return IsLink(path) ? MoveMarker.Invalid : MoveMarker.Absent;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return MoveMarker.Invalid;
        }
    }

    private static string WithoutLineEnd(string text)
    {
        var ending = text.EndsWith(WindowsLineEnd, StringComparison.Ordinal) ? WindowsLineEnd : LineEnd;
        return text.EndsWith(ending, StringComparison.Ordinal) ? text[..^ending.Length] : text;
    }

    private static bool IsLink(string path)
    {
        try
        {
            return new FileInfo(path).LinkTarget is not null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return true;
        }
    }
}
