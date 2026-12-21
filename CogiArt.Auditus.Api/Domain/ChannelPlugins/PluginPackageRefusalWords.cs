// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.ChannelPlugins;

/// <summary>
/// The fixed wire word of every <see cref="PluginPackageRefusal"/> (the <c>reason</c> of a 400 answer), as the UI uses them.
/// </summary>
public static class PluginPackageRefusalWords
{
    private static readonly IReadOnlyDictionary<PluginPackageRefusal, string> Words = new Dictionary<PluginPackageRefusal, string>
    {
        [PluginPackageRefusal.NotZip] = "notZip",
        [PluginPackageRefusal.TooLarge] = "tooLarge",
        [PluginPackageRefusal.TooManyEntries] = "tooManyEntries",
        [PluginPackageRefusal.UnsafeEntry] = "unsafeEntry",
        [PluginPackageRefusal.UnknownEntry] = "unknownEntry",
        [PluginPackageRefusal.ManifestMissing] = "manifestMissing",
        [PluginPackageRefusal.ManifestInvalid] = "manifestInvalid",
        [PluginPackageRefusal.ScriptMissing] = "scriptMissing",
        [PluginPackageRefusal.ScriptTooLarge] = "scriptTooLarge",
        [PluginPackageRefusal.FormatUnsupported] = "formatUnsupported",
        [PluginPackageRefusal.TypeLanguage] = "typeLanguage",
        [PluginPackageRefusal.TypeUnknown] = "typeUnknown",
        [PluginPackageRefusal.ApiTooNew] = "apiTooNew",
        [PluginPackageRefusal.InvalidId] = "invalidId",
        [PluginPackageRefusal.InvalidVersion] = "invalidVersion",
        [PluginPackageRefusal.InvalidText] = "invalidText",
        [PluginPackageRefusal.InvalidField] = "invalidField",
        [PluginPackageRefusal.InvalidRoute] = "invalidRoute",
        [PluginPackageRefusal.InvalidHost] = "invalidHost",
        [PluginPackageRefusal.InvalidAuth] = "invalidAuth",
        [PluginPackageRefusal.InvalidOpenLink] = "invalidOpenLink",
        [PluginPackageRefusal.InvalidTranslation] = "invalidTranslation",
        [PluginPackageRefusal.SignatureInvalid] = "signatureInvalid",
        [PluginPackageRefusal.FieldInUse] = "fieldInUse",
        [PluginPackageRefusal.HashMismatch] = "hashMismatch",
        [PluginPackageRefusal.ScriptInvalid] = "scriptInvalid",
    };

    /// <summary>
    /// The wire word of a refusal.
    /// </summary>
    /// <param name="refusal">The refusal</param>
    public static string Of(PluginPackageRefusal refusal) => Words[refusal];
}
