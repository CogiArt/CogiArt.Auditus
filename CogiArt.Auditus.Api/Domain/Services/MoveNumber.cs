// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;

namespace CogiArt.Auditus.Api.Domain.Services;

/// <summary>
/// The one written form of the number of a move: a GUID in lower case with hyphens, nothing around it. Every other form is refused, so
/// the marker file, the command line and the message carry the same characters.
/// </summary>
public static class MoveNumber
{
    public const string Form = "D";

    /// <param name="number">The number of a move</param>
    public static string Text(Guid number) => number.ToString(Form);

    /// <param name="text">The text to read</param>
    /// <param name="number">The number when the text has the one form</param>
    public static bool TryParse([NotNullWhen(true)] string? text, out Guid number) =>
        Guid.TryParseExact(text, Form, out number)
        && number != Guid.Empty
        && string.Equals(Text(number), text, StringComparison.Ordinal);
}
