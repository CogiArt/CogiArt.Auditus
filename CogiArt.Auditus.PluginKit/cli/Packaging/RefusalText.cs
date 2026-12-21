// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.ChannelPlugins;

namespace CogiArt.Auditus.PluginKit.Cli.Packaging;

/// <summary>
/// One plain sentence for every reason the server can refuse a package.
/// </summary>
public static class RefusalText
{
    private static readonly IReadOnlyDictionary<PluginPackageRefusal, string> Sentences = new Dictionary<PluginPackageRefusal, string>
    {
        [PluginPackageRefusal.NotZip] = "The file is not a readable ZIP.",
        [PluginPackageRefusal.TooLarge] = "The package or one of its files is too large (512 KiB packed, 1 MiB unpacked, 64 KiB for the manifest and each translation).",
        [PluginPackageRefusal.TooManyEntries] = "The package has more than 20 entries.",
        [PluginPackageRefusal.UnsafeEntry] = "An entry name is not safe (duplicate, folder trick, backslash or control character).",
        [PluginPackageRefusal.UnknownEntry] = "The package holds a file that is not allowed. Allowed: manifest.json, plugin.js, plugin.ts, README.md, LICENSE, signature.sig and i18n/de|en|fr|it.json.",
        [PluginPackageRefusal.ManifestMissing] = "manifest.json is missing.",
        [PluginPackageRefusal.ManifestInvalid] = "manifest.json is not valid JSON of the expected shape.",
        [PluginPackageRefusal.ScriptMissing] = "plugin.js is missing, empty or not UTF-8 text.",
        [PluginPackageRefusal.ScriptTooLarge] = "plugin.js is larger than 256 KiB.",
        [PluginPackageRefusal.ScriptInvalid] = "plugin.js does not parse as an ES module, is nested too deeply, or holds a template literal with an expression or a tagged template.",
        [PluginPackageRefusal.FormatUnsupported] = "The manifest format is not 1.",
        [PluginPackageRefusal.TypeLanguage] = "Language packages are reserved for later and cannot be installed yet.",
        [PluginPackageRefusal.TypeUnknown] = "The manifest type is not \"channel\".",
        [PluginPackageRefusal.ApiTooNew] = "The plugin needs a newer script API than this Auditus knows (only API 1 exists).",
        [PluginPackageRefusal.InvalidId] = "The id must be a lower-case letter followed by 2 to 39 lower-case letters, digits or dashes.",
        [PluginPackageRefusal.InvalidVersion] = "The version must look like 1.2.3.",
        [PluginPackageRefusal.InvalidText] = "A text of the manifest is too long, empty or not plain text (no < or >, no control, direction or invisible format characters), or a name equal to a built-in channel (Slack, Telegram, Hacker News ...).",
        [PluginPackageRefusal.InvalidField] = "An account field is wrong (key, type, length, a second host field or too many fields).",
        [PluginPackageRefusal.InvalidRoute] = "A route is wrong (name, method, path, placeholders, query or body keys, a POST without a reason, or too many routes).",
        [PluginPackageRefusal.InvalidHost] = "A host is not a public host name, or a route points at a host field that does not exist.",
        [PluginPackageRefusal.InvalidAuth] = "A credential rule is wrong (type, header name, prefix, or a secret or user field that does not exist).",
        [PluginPackageRefusal.InvalidOpenLink] = "The link to open a message is wrong (https only, a fixed host or the host field, placeholders {id} and {conversation} only).",
        [PluginPackageRefusal.InvalidTranslation] = "A file in i18n/ is wrong (not valid JSON, an unknown key, a field that does not exist, or a text that is too long).",
        [PluginPackageRefusal.SignatureInvalid] = "The signature does not match the package contents.",
        [PluginPackageRefusal.FieldInUse] = "An update drops or retypes a field that an account uses.",
        [PluginPackageRefusal.HashMismatch] = "The package is not the one that was previewed.",
    };

    /// <param name="refusal">The refusal</param>
    public static string Of(PluginPackageRefusal refusal) => Sentences[refusal];
}
