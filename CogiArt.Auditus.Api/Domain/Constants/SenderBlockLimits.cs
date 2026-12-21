// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Constants;

/// <summary>
/// The limits of the sender block rules: how many rules the owner may keep, the length of the stored sender (an address or a domain,
/// the length a stored sender address may have) and of the optional subject word or phrase, and the parts of an address the owner types
/// in himself (local part and domain lengths of RFC 5321, the characters allowed in a local part besides letters and digits).
/// </summary>
public static class SenderBlockLimits
{
    public const int MaxRules = 200;
    public const int MaxSenderLength = FieldLimits.HostLength;
    public const int MaxSubjectPhraseLength = 100;
    public const char AddressSeparator = '@';
    public const int MaxLocalPartLength = 64;
    public const int MaxDomainLength = 253;
    public const string LocalPartSpecials = "!#$%&'*+/=?^_`{|}~.-";
}
