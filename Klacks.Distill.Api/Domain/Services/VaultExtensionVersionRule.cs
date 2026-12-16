// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.RegularExpressions;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The one rule for the extension version a device request carries: exactly three dot-separated whole numbers without a leading zero,
/// each at most <see cref="VaultExtensionVersions.MaxPartValue"/> (the manifest version of the extension, for example <c>0.2.0</c>).
/// Anything else (missing, blank, a fourth part, a label, a sign, a blank inside) counts as no version. Versions are compared part by
/// part as numbers; a missing or malformed version is too old.
/// </summary>
public static partial class VaultExtensionVersionRule
{
    private const char Separator = '.';

    /// <param name="value">The header value a client sent, or null</param>
    /// <returns>The version to store, or null when it is missing or malformed</returns>
    public static string? Read(string? value) => value is not null && TryParts(value, out _) ? value : null;

    /// <param name="version">A version from <see cref="Read"/>, or null</param>
    /// <returns>Whether that version is at least <see cref="VaultExtensionVersions.MinimumSupported"/></returns>
    public static VaultExtensionVersionCheck Check(string? version)
    {
        if (version is null || !TryParts(version, out var parts) || !TryParts(VaultExtensionVersions.MinimumSupported, out var minimum))
        {
            return VaultExtensionVersionCheck.ExtensionTooOld;
        }

        return Compare(parts, minimum) >= 0 ? VaultExtensionVersionCheck.Supported : VaultExtensionVersionCheck.ExtensionTooOld;
    }

    /// <summary>Compares two well-formed versions part by part; negative when <paramref name="left"/> is older.</summary>
    /// <param name="left">A well-formed version</param>
    /// <param name="right">A well-formed version</param>
    public static int Compare(string left, string right)
    {
        if (!TryParts(left, out var leftParts) || !TryParts(right, out var rightParts))
        {
            throw new ArgumentException("Both versions must be well-formed.");
        }

        return Compare(leftParts, rightParts);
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
