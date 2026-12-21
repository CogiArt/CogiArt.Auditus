// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text;

namespace CogiArt.Auditus.Api.Domain.ChannelPlugins;

/// <summary>
/// The publisher signature of a package (design D9 and section 2): ECDSA P-256 with SHA-256, DER encoded as written by
/// <c>openssl dgst -sign</c>, over the canonical bytes: for every file entry but <c>signature.sig</c>, ordered by name (ordinal),
/// the UTF-8 of <c>name + "\n" + lower-case hex SHA-256 of the content + "\n"</c>. The public key is SubjectPublicKeyInfo bytes.
/// </summary>
public static class PluginSignature
{
    public const string SignatureEntry = "signature.sig";

    private const int CurveBits = 256;
    private const char LineEnd = '\n';

    /// <summary>
    /// The bytes the signature covers.
    /// </summary>
    /// <param name="entries">Every file entry of the package by name; a <c>signature.sig</c> entry is left out</param>
    public static byte[] CanonicalBytes(IReadOnlyDictionary<string, byte[]> entries)
    {
        var builder = new StringBuilder();
        foreach (var name in entries.Keys.Where(name => name != SignatureEntry).Order(StringComparer.Ordinal))
        {
            builder.Append(name).Append(LineEnd).Append(Convert.ToHexStringLower(SHA256.HashData(entries[name]))).Append(LineEnd);
        }

        return Encoding.UTF8.GetBytes(builder.ToString());
    }

    /// <summary>
    /// True when the signature verifies with the key; false for any malformed key or signature.
    /// </summary>
    /// <param name="canonical">The canonical bytes</param>
    /// <param name="signature">The DER signature</param>
    /// <param name="publicKey">The SubjectPublicKeyInfo of a P-256 key</param>
    public static bool Verifies(byte[] canonical, byte[] signature, byte[] publicKey)
    {
        try
        {
            using var key = ECDsa.Create();
            key.ImportSubjectPublicKeyInfo(publicKey, out _);
            return key.KeySize == CurveBits
                && key.VerifyData(canonical, signature, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    /// <summary>
    /// Signs the canonical bytes (the command-line kit's <c>sign</c>).
    /// </summary>
    /// <param name="canonical">The canonical bytes</param>
    /// <param name="privateKey">A P-256 private key</param>
    public static byte[] Sign(byte[] canonical, ECDsa privateKey) =>
        privateKey.SignData(canonical, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
}
