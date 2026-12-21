// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Services;

namespace CogiArt.Auditus.Api.Domain.ChannelPlugins;

/// <summary>
/// The shape rules of manifest values: ids, versions, keys, route names, query and body keys, path segments, placeholder values,
/// header names and plain text. None of them throws.
/// </summary>
public static partial class PluginManifestRules
{
    public const char PlaceholderStart = '{';
    public const char PlaceholderEnd = '}';

    private const char FirstPrintableAscii = ' ';
    private const char LastPrintableAscii = '~';
    private const string CurrentSegment = ".";
    private const string ParentSegment = "..";

    public static bool IsId(string? value) => value is not null && IdPattern().IsMatch(value);

    public static bool IsVersion(string? value) => value is not null && VersionPattern().IsMatch(value);

    public static bool IsKey(string? value) => value is not null && KeyPattern().IsMatch(value);

    public static bool IsRouteName(string? value) => value is not null && RouteNamePattern().IsMatch(value);

    public static bool IsQueryKey(string? value) => value is not null && QueryKeyPattern().IsMatch(value);

    public static bool IsBodyKey(string? value) => value is not null && BodyKeyPattern().IsMatch(value);

    public static bool IsHeaderName(string? value) => value is not null && HeaderNamePattern().IsMatch(value);

    public static bool IsLiteralSegment(string value) => LiteralSegmentPattern().IsMatch(value) && !IsDotSegment(value);

    /// <summary>
    /// True for a value a script may put into a path placeholder or use as a message id: the safe characters of design section 2,
    /// 1 to <see cref="ChannelPluginLimits.MaxPlaceholderValueChars"/> long, never <c>.</c> or <c>..</c>.
    /// </summary>
    /// <param name="value">The value</param>
    public static bool IsSegmentValue(string? value) =>
        value is not null && SegmentValuePattern().IsMatch(value) && !IsDotSegment(value);

    /// <summary>
    /// True for text without control characters, direction or invisible format characters (as <see cref="TextSanitizer"/> removes them),
    /// angle brackets or surrounding white space, at most <paramref name="maxChars"/>
    /// long; empty only when not required.
    /// </summary>
    /// <param name="text">The text</param>
    /// <param name="maxChars">The longest allowed text</param>
    /// <param name="required">True when the text must not be empty</param>
    public static bool IsPlainText(string? text, int maxChars, bool required)
    {
        if (string.IsNullOrEmpty(text))
        {
            return !required;
        }

        return text.Length <= maxChars
            && text.Trim().Length == text.Length
            && !text.Any(character => char.IsControl(character) || character is '<' or '>')
            && TextSanitizer.RemoveFormatCharacters(text).Length == text.Length
            && IsWellFormed(text);
    }

    /// <summary>
    /// True when <paramref name="name"/>, compared by its letters and digits only and without regard to case, is the name of a built-in
    /// channel or platform (every member of <see cref="SourceKind"/> and <see cref="MessagePlatform"/>, so a new channel is covered).
    /// </summary>
    /// <param name="name">A plugin name, in any language</param>
    public static bool IsBuiltInChannelName(string? name) => name is not null && BuiltInChannelNames.Contains(LettersAndDigits(name));

    private static readonly HashSet<string> BuiltInChannelNames =
        Enum.GetNames<SourceKind>().Concat(Enum.GetNames<MessagePlatform>()).Select(LettersAndDigits).ToHashSet(StringComparer.Ordinal);

    private static string LettersAndDigits(string text) =>
        string.Concat(text.Where(char.IsLetterOrDigit)).ToUpperInvariant();

    /// <summary>
    /// True for a header prefix of printable ASCII, at most <see cref="ChannelPluginLimits.MaxHeaderPrefixChars"/> long.
    /// </summary>
    /// <param name="prefix">The prefix</param>
    public static bool IsHeaderPrefix(string prefix) =>
        prefix.Length <= ChannelPluginLimits.MaxHeaderPrefixChars
        && prefix.All(character => character is >= FirstPrintableAscii and <= LastPrintableAscii);

    /// <summary>
    /// The placeholder name and literal suffix of a template segment such as <c>{id}.json</c>, or null when it is no placeholder.
    /// </summary>
    /// <param name="segment">The template segment</param>
    public static (string Name, string Suffix)? PlaceholderOf(string segment)
    {
        var match = PlaceholderSegmentPattern().Match(segment);
        return match.Success ? (match.Groups["name"].Value, match.Groups["suffix"].Value) : null;
    }

    private static bool IsWellFormed(string text)
    {
        for (var index = 0; index < text.Length; index++)
        {
            if (char.IsHighSurrogate(text[index]) && index + 1 < text.Length && char.IsLowSurrogate(text[index + 1]))
            {
                index++;
            }
            else if (char.IsSurrogate(text[index]))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsDotSegment(string value) => value is CurrentSegment or ParentSegment;

    [GeneratedRegex(@"\A[a-z][a-z0-9-]{2,39}\z", RegexOptions.CultureInvariant)]
    private static partial Regex IdPattern();

    [GeneratedRegex(@"\A(0|[1-9][0-9]{0,5})\.(0|[1-9][0-9]{0,5})\.(0|[1-9][0-9]{0,5})\z", RegexOptions.CultureInvariant)]
    private static partial Regex VersionPattern();

    [GeneratedRegex(@"\A[a-z][A-Za-z0-9_]{0,31}\z", RegexOptions.CultureInvariant)]
    private static partial Regex KeyPattern();

    [GeneratedRegex(@"\A[a-z][A-Za-z0-9_-]{0,39}\z", RegexOptions.CultureInvariant)]
    private static partial Regex RouteNamePattern();

    [GeneratedRegex(@"\A[A-Za-z0-9._~\[\]-]{1,40}\z", RegexOptions.CultureInvariant)]
    private static partial Regex QueryKeyPattern();

    [GeneratedRegex(@"\A[A-Za-z_][A-Za-z0-9_]{0,39}\z", RegexOptions.CultureInvariant)]
    private static partial Regex BodyKeyPattern();

    [GeneratedRegex(@"\A[A-Za-z0-9-]{1,64}\z", RegexOptions.CultureInvariant)]
    private static partial Regex HeaderNamePattern();

    [GeneratedRegex(@"\A[A-Za-z0-9._~:@!$+=-]{1,100}\z", RegexOptions.CultureInvariant)]
    private static partial Regex LiteralSegmentPattern();

    [GeneratedRegex(@"\A[A-Za-z0-9._~:@!$+=-]{1,200}\z", RegexOptions.CultureInvariant)]
    private static partial Regex SegmentValuePattern();

    [GeneratedRegex(@"\A\{(?<name>[a-z][A-Za-z0-9_]{0,31})\}(?<suffix>[A-Za-z0-9._~:@!$+=-]{0,40})\z", RegexOptions.CultureInvariant)]
    private static partial Regex PlaceholderSegmentPattern();
}
