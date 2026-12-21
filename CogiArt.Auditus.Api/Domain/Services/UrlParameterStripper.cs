// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;

namespace CogiArt.Auditus.Api.Domain.Services;

/// <summary>
/// Cuts the query string and the fragment from every http or https address, and every address that starts with "www.", in a text,
/// so the address keeps only its scheme, host and path: the usual place of tracking and one-click sign-in parameters. Best effort,
/// not a guarantee: a token in the path itself, a user name and password before the host, an address broken over two lines, another
/// scheme and an address without "www." or a scheme stay as they are.
/// </summary>
public static partial class UrlParameterStripper
{
    private const string AddressPattern = @"(?:https?://|www\.)[^\s<>""'`)\]}]+";
    private static readonly char[] ParameterStarts = ['?', '#'];

    /// <param name="text">The plain text of a mail; null becomes an empty string</param>
    public static string Strip(string? text) =>
        string.IsNullOrEmpty(text) ? string.Empty : Address().Replace(text, match => WithoutParameters(match.Value));

    private static string WithoutParameters(string address)
    {
        var start = address.IndexOfAny(ParameterStarts);
        return start < 0 ? address : address[..start];
    }

    [GeneratedRegex(AddressPattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Address();
}
