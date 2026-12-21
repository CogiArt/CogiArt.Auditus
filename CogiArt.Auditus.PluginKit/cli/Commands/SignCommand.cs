// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;
using CogiArt.Auditus.PluginKit.Cli.Packaging;

namespace CogiArt.Auditus.PluginKit.Cli.Commands;

/// <summary>
/// <c>sign &lt;zip&gt; --key &lt;pem file&gt;</c>: adds <c>signature.sig</c> (ECDSA P-256, SHA-256, over the sorted entry hashes, as the
/// server verifies it) and rewrites the ZIP in the same reproducible form. The signature is checked with the public half of the key
/// before anything is written. The key file is read and never printed. <c>--out</c> names another file; the default replaces the input.
/// </summary>
public sealed class SignCommand : ICliCommand
{
    private const string P256Oid = "1.2.840.10045.3.1.7";

    public string Name => "sign";

    public async Task<int> RunAsync(ParsedArguments arguments, CliConsole console, CancellationToken cancellationToken)
    {
        var keyPath = arguments.Single("key");
        if (arguments.Positional.Count != 1 || keyPath is null)
        {
            throw new CliException(ExitCodes.Usage, "Usage: auditus-plugin sign <zip> --key <pem file>");
        }

        var zipPath = arguments.Positional[0];
        if (!File.Exists(zipPath))
        {
            throw new CliException(ExitCodes.FileProblem, $"The file {zipPath} does not exist.");
        }

        var entries = PackageFiles.ReadZip(await File.ReadAllBytesAsync(zipPath, cancellationToken));
        entries.Remove(PackageFiles.SignatureEntry);
        PackageSource.Check(StoredZipWriter.Build(entries), []);

        using var key = LoadKey(keyPath);
        var signature = PluginSignature.Sign(PluginSignature.CanonicalBytes(entries), key);
        if (!PluginSignature.Verifies(PluginSignature.CanonicalBytes(entries), signature, key.ExportSubjectPublicKeyInfo()))
        {
            throw new CliException(ExitCodes.Unexpected, "The signature could not be checked with the key. Nothing was written.");
        }

        entries[PackageFiles.SignatureEntry] = signature;
        var zip = StoredZipWriter.Build(entries);
        var target = arguments.Single("out") ?? zipPath;
        await File.WriteAllBytesAsync(target, zip, cancellationToken);
        console.Out.WriteLine($"Signed {target}");
        console.Out.WriteLine($"{zip.Length} bytes, SHA-256 {PluginPackageReader.HashOf(zip)}");
        console.Out.WriteLine("Auditus shows the package as signed only when its own publisher key (the public half of this key) is built in.");
        return ExitCodes.Ok;
    }

    private static ECDsa LoadKey(string path)
    {
        if (!File.Exists(path))
        {
            throw new CliException(ExitCodes.FileProblem, $"The key file {path} does not exist.");
        }

        var key = ECDsa.Create();
        try
        {
            key.ImportFromPem(File.ReadAllText(path));
            if (key.ExportParameters(includePrivateParameters: false).Curve.Oid.Value != P256Oid)
            {
                throw new CryptographicException();
            }
        }
        catch (Exception exception) when (exception is CryptographicException or ArgumentException)
        {
            key.Dispose();
            throw new CliException(ExitCodes.FileProblem, "The key file is not a P-256 private key in PEM format.");
        }

        return key;
    }
}
