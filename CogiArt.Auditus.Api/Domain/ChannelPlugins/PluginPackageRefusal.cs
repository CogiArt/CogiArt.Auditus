// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.ChannelPlugins;

/// <summary>
/// Why a channel plugin package was refused; the wire word of each value is in <see cref="PluginPackageRefusalWords"/>.
/// </summary>
public enum PluginPackageRefusal
{
    NotZip = 0,
    TooLarge = 1,
    TooManyEntries = 2,
    UnsafeEntry = 3,
    UnknownEntry = 4,
    ManifestMissing = 5,
    ManifestInvalid = 6,
    ScriptMissing = 7,
    ScriptTooLarge = 8,
    FormatUnsupported = 9,
    TypeLanguage = 10,
    TypeUnknown = 11,
    ApiTooNew = 12,
    InvalidId = 13,
    InvalidVersion = 14,
    InvalidText = 15,
    InvalidField = 16,
    InvalidRoute = 17,
    InvalidHost = 18,
    InvalidAuth = 19,
    InvalidOpenLink = 20,
    InvalidTranslation = 21,
    SignatureInvalid = 22,
    FieldInUse = 23,
    HashMismatch = 24,
    ScriptInvalid = 25,
}
