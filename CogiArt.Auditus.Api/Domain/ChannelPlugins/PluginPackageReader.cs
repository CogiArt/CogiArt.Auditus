// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace CogiArt.Auditus.Api.Domain.ChannelPlugins;

/// <summary>
/// Turns the bytes of a ZIP into a validated <see cref="ChannelPluginPackage"/> (design section 2) or a fixed refusal. The ZIP may hold
/// at most <see cref="ChannelPluginLimits.MaxPackageBytes"/>, <see cref="ChannelPluginLimits.MaxEntries"/> entries and
/// <see cref="ChannelPluginLimits.MaxUnpackedBytes"/> unpacked; the unpacked size is counted on the bytes really read, never taken
/// from the archive's headers, and reading stops at the first byte over a limit. Only the known entry names are accepted (the folder
/// <c>i18n/</c> may appear as its own entry); a duplicate (also in another letter case) or a name with a backslash, a leading slash,
/// <c>..</c>, a colon or a control character is unsafe. Texts are strict UTF-8. With a public key, a present <c>signature.sig</c>
/// must verify (otherwise <see cref="PluginPackageRefusal.SignatureInvalid"/>); without a key nothing counts as signed. The script is
/// never executed here.
/// </summary>
/// <param name="publicKey">The SubjectPublicKeyInfo of the publisher key; null or empty when Auditus has none</param>
/// <param name="scriptCheck">Checks the shape of <c>plugin.js</c> (in the host: <c>PluginScriptShape</c>)</param>
public sealed class PluginPackageReader(byte[]? publicKey, IPluginScriptCheck scriptCheck)
{
    public const string ManifestEntry = "manifest.json";
    public const string ScriptEntry = "plugin.js";
    public const string SourceEntry = "plugin.ts";
    public const string ReadmeEntry = "README.md";
    public const string LicenceEntry = "LICENSE";
    public const string TranslationFolder = "i18n/";
    public const string TranslationExtension = ".json";

    public static readonly IReadOnlyList<string> Languages = ["de", "en", "fr", "it"];

    private const int ReadChunkBytes = 8192;
    private const string ParentMarker = "..";
    private const char Backslash = '\\';
    private const char Slash = '/';
    private const char Colon = ':';

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    private static readonly IReadOnlyDictionary<string, long> EntryLimits = BuildEntryLimits();

    public bool HasKey => publicKey is { Length: > 0 };

    /// <summary>
    /// Lower-case hex SHA-256 of the package bytes, the value the install request names.
    /// </summary>
    /// <param name="zip">The package bytes</param>
    public static string HashOf(byte[] zip) => Convert.ToHexStringLower(SHA256.HashData(zip));

    /// <param name="zip">The package bytes</param>
    public PluginPackageReadResult Read(byte[] zip)
    {
        try
        {
            return PluginPackageReadResult.Ok(ReadPackage(zip));
        }
        catch (PluginPackageRefusedException refused)
        {
            return PluginPackageReadResult.Refused(refused.Refusal);
        }
    }

    private static Dictionary<string, long> BuildEntryLimits()
    {
        var limits = new Dictionary<string, long>(StringComparer.Ordinal)
        {
            [ManifestEntry] = ChannelPluginLimits.MaxManifestBytes,
            [ScriptEntry] = ChannelPluginLimits.MaxScriptBytes,
            [SourceEntry] = ChannelPluginLimits.MaxSourceBytes,
            [ReadmeEntry] = ChannelPluginLimits.MaxUnpackedBytes,
            [LicenceEntry] = ChannelPluginLimits.MaxUnpackedBytes,
            [PluginSignature.SignatureEntry] = ChannelPluginLimits.MaxSignatureBytes,
        };
        foreach (var language in Languages)
        {
            limits[TranslationFolder + language + TranslationExtension] = ChannelPluginLimits.MaxTranslationBytes;
        }

        return limits;
    }

    private ChannelPluginPackage ReadPackage(byte[] zip)
    {
        if (zip.LongLength > ChannelPluginLimits.MaxPackageBytes)
        {
            throw new PluginPackageRefusedException(PluginPackageRefusal.TooLarge);
        }

        var entries = Unpack(zip);
        var manifestBytes = entries.GetValueOrDefault(ManifestEntry) ?? throw new PluginPackageRefusedException(PluginPackageRefusal.ManifestMissing);
        var scriptBytes = entries.GetValueOrDefault(ScriptEntry) ?? throw new PluginPackageRefusedException(PluginPackageRefusal.ScriptMissing);

        var manifest = PluginManifestReader.Read(Decode(manifestBytes, PluginPackageRefusal.ManifestInvalid));
        var script = Decode(scriptBytes, PluginPackageRefusal.ScriptMissing);
        PluginManifestReader.Require(script.Trim().Length > 0, PluginPackageRefusal.ScriptMissing);
        PluginManifestReader.Require(scriptCheck.IsAccepted(script), PluginPackageRefusal.ScriptInvalid);

        var texts = new Dictionary<string, PluginTexts>(StringComparer.Ordinal);
        foreach (var language in Languages)
        {
            if (entries.TryGetValue(TranslationFolder + language + TranslationExtension, out var bytes))
            {
                texts[language] = PluginTranslationReader.Read(Decode(bytes, PluginPackageRefusal.InvalidTranslation), manifest);
            }
        }

        return new ChannelPluginPackage(manifest, script, texts, HashOf(zip), IsSigned(entries));
    }

    private bool IsSigned(IReadOnlyDictionary<string, byte[]> entries)
    {
        if (!HasKey || !entries.TryGetValue(PluginSignature.SignatureEntry, out var signature))
        {
            return false;
        }

        PluginManifestReader.Require(
            PluginSignature.Verifies(PluginSignature.CanonicalBytes(entries), signature, publicKey!), PluginPackageRefusal.SignatureInvalid);
        return true;
    }

    private static Dictionary<string, byte[]> Unpack(byte[] zip)
    {
        try
        {
            using var archive = new ZipArchive(new MemoryStream(zip, writable: false), ZipArchiveMode.Read);
            if (archive.Entries.Count > ChannelPluginLimits.MaxEntries)
            {
                throw new PluginPackageRefusedException(PluginPackageRefusal.TooManyEntries);
            }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var entries = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            long total = 0;
            foreach (var entry in archive.Entries)
            {
                var name = entry.FullName;
                if (IsUnsafe(name) || !seen.Add(name))
                {
                    throw new PluginPackageRefusedException(PluginPackageRefusal.UnsafeEntry);
                }

                if (name == TranslationFolder)
                {
                    PluginManifestReader.Require(ReadBounded(entry, 0, ref total).Length == 0, PluginPackageRefusal.UnsafeEntry);
                    continue;
                }

                if (!EntryLimits.TryGetValue(name, out var limit))
                {
                    throw new PluginPackageRefusedException(PluginPackageRefusal.UnknownEntry);
                }

                entries[name] = ReadBounded(entry, limit, ref total);
            }

            return entries;
        }
        catch (Exception exception) when (exception is InvalidDataException or NotSupportedException or IOException)
        {
            throw new PluginPackageRefusedException(PluginPackageRefusal.NotZip);
        }
    }

    private static bool IsUnsafe(string name) =>
        name.Length == 0
        || name.Contains(Backslash)
        || name.StartsWith(Slash)
        || name.Contains(ParentMarker, StringComparison.Ordinal)
        || name.Contains(Colon)
        || name.Any(char.IsControl);

    private static byte[] ReadBounded(ZipArchiveEntry entry, long limit, ref long total)
    {
        using var stream = entry.Open();
        using var buffer = new MemoryStream();
        var chunk = new byte[ReadChunkBytes];
        int read;
        while ((read = stream.Read(chunk, 0, chunk.Length)) > 0)
        {
            total += read;
            if (total > ChannelPluginLimits.MaxUnpackedBytes)
            {
                throw new PluginPackageRefusedException(PluginPackageRefusal.TooLarge);
            }

            if (buffer.Length + read > limit)
            {
                throw new PluginPackageRefusedException(
                    entry.FullName == ScriptEntry ? PluginPackageRefusal.ScriptTooLarge : PluginPackageRefusal.TooLarge);
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }

    private static string Decode(byte[] bytes, PluginPackageRefusal refusal)
    {
        try
        {
            var text = StrictUtf8.GetString(bytes);
            return text.Length > 0 && text[0] == '﻿' ? text[1..] : text;
        }
        catch (DecoderFallbackException)
        {
            throw new PluginPackageRefusedException(refusal);
        }
    }
}
