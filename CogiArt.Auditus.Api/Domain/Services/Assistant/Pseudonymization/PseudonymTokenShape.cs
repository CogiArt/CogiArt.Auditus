// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// The shared pieces of the token grammar. The restorer and the neutraliser build their patterns from the same prefix list and the
/// same boundary rule, so every string the restorer would turn into a real value is also found and made unusable by the neutraliser.
/// A canonical token is a prefix in capitals, an ASCII hyphen, exactly four digits, an optional hyphen with one digit (a name part) and,
/// for a name, an optional lower-case s; it must not touch a letter or digit on either side.
/// </summary>

namespace CogiArt.Auditus.Api.Domain.Services.Assistant.Pseudonymization;

internal static class PseudonymTokenShape
{
    internal const string PrefixAlternation = "NAME|MAIL|TEL|URL|IBAN|AHV|REF|ADDR";

    internal const string BoundaryBefore = @"(?<![\p{L}\p{N}])";

    internal const string BoundaryAfter = @"(?![\p{L}\p{N}])";

    internal const string DigitsPattern = @"\d{4}";

    internal const string ShortDigitsPattern = @"\d{1,3}";

    internal const string HyphenLike = @"[\-_\u2010-\u2013]";

    /// <param name="digits">The digits of a token, of any script</param>
    internal static bool StartsWithZero(string digits) => char.GetNumericValue(digits[0]) == 0;
}
