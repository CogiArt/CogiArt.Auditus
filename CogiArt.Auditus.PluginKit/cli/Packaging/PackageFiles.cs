// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.IO.Compression;
using System.Text;

namespace CogiArt.Auditus.PluginKit.Cli.Packaging;

/// <summary>
/// Reads and writes the entries of a package: the file entries of a ZIP by name, the text normalisation that keeps a package the same
/// on every machine (line ends are LF), and the entries of a package folder.
/// </summary>
public static class PackageFiles
{
    public const string SignatureEntry = "signature.sig";

    private const string FolderSuffix = "/";
    private const char Slash = '/';
    private static readonly byte[] CarriageReturnLineFeed = Encoding.ASCII.GetBytes("\r\n");

    /// <summary>
    /// The file entries of a ZIP by name (ordinal order); folder entries are left out. A malformed ZIP is a refused package.
    /// </summary>
    /// <param name="zip">The package bytes</param>
    public static SortedDictionary<string, byte[]> ReadZip(byte[] zip)
    {
        var entries = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
        try
        {
            using var archive = new ZipArchive(new MemoryStream(zip, writable: false), ZipArchiveMode.Read);
            foreach (var entry in archive.Entries.Where(entry => !entry.FullName.EndsWith(FolderSuffix, StringComparison.Ordinal)))
            {
                using var stream = entry.Open();
                using var content = new MemoryStream();
                stream.CopyTo(content);
                entries[entry.FullName] = content.ToArray();
            }
        }
        catch (Exception exception) when (exception is InvalidDataException or NotSupportedException or IOException)
        {
            throw new CliException(ExitCodes.PackageRefused, "The file is not a ZIP package.");
        }

        return entries;
    }

    /// <summary>
    /// The bytes with every CR LF turned into LF; a checkout with CR LF line ends then packs the same bytes as one with LF.
    /// </summary>
    /// <param name="content">The file bytes</param>
    public static byte[] NormaliseLineEnds(byte[] content)
    {
        if (content.AsSpan().IndexOf(CarriageReturnLineFeed) < 0)
        {
            return content;
        }

        using var result = new MemoryStream(content.Length);
        for (var index = 0; index < content.Length; index++)
        {
            if (content[index] == (byte)'\r' && index + 1 < content.Length && content[index + 1] == (byte)'\n')
            {
                continue;
            }

            result.WriteByte(content[index]);
        }

        return result.ToArray();
    }

    /// <summary>
    /// Every file below a folder by its relative name with '/' separators, line ends normalised.
    /// </summary>
    /// <param name="root">The package root (the folder <c>dist</c>)</param>
    public static SortedDictionary<string, byte[]> ReadFolder(string root)
    {
        var entries = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
        {
            var name = Path.GetRelativePath(root, file).Replace(Path.DirectorySeparatorChar, Slash);
            entries[name] = NormaliseLineEnds(File.ReadAllBytes(file));
        }

        return entries;
    }
}
