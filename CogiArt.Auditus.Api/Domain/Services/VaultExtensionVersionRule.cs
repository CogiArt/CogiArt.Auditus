// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.RegularExpressions;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Domain.Services;

/// <summary>
/// The one rule for the extension version a device request carries: exactly three dot-separated whole numbers without a leading zero,
/// each at most <see cref="VaultExtensionVersions.MaxPartValue"/> (the manifest version of the extension, for example <c>0.2.1</c>).
/// Anything else (missing, blank, a fourth part, a label, a sign, a blank inside) counts as no version. Versions are compared part by
/// part as numbers; a missing or malformed version is too old.
/// </summary>
public static partial class VaultExtensionVersionRule
{
    private const char Separator = '.';

    private static readonly int[] Minimum = TryParts(VaultExtensionVersions.MinimumSupported, out var minimum)
        ? minimum
        : throw new InvalidOperationException("The minimum extension version is not a well-formed version.");

    /// <param name="value">The header value a client sent, or null</param>
    /// <returns>The version to store, or null when it is missing or malformed</returns>
    public static string? Read(string? value) => value is not null && TryParts(value, out _) ? value : null;

    /// <param name="version">A version from <see cref="Read"/>, or null</param>
    /// <returns>Whether that version is at least <see cref="VaultExtensionVersions.MinimumSupported"/></returns>
    public static VaultExtensionVersionCheck Check(string? version)
    {
        if (version is null || !TryParts(version, out var parts))
        {
            return VaultExtensionVersionCheck.ExtensionTooOld;
        }

        return Compare(parts, Minimum) >= 0 ? VaultExtensionVersionCheck.Supported : VaultExtensionVersionCheck.ExtensionTooOld;
    }

    private static int Compare(int[] left, int[] right)
    {
        for (var index = 0; index < left.Length; index++)
        {
            var order = left[index].CompareTo(right[index]);
            if (order != 0)
            {
                return order;
            }
        }

        return 0;
    }

    private static bool TryParts(string value, out int[] parts)
    {
        parts = [];
        if (value.Length > VaultExtensionVersions.MaxLength || !VersionPattern().IsMatch(value))
        {
            return false;
        }

        parts = value.Split(Separator).Select(part => int.Parse(part, NumberStyles.None, CultureInfo.InvariantCulture)).ToArray();
        return parts.All(part => part <= VaultExtensionVersions.MaxPartValue);
    }

    [GeneratedRegex(@"\A(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})\z", RegexOptions.CultureInvariant)]
    private static partial Regex VersionPattern();
}
