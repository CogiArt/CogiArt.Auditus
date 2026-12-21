// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace CogiArt.Auditus.PluginKit.Cli.Packaging;

/// <summary>
/// Writes a ZIP that depends on the entry names and contents only: entries sorted by name (ordinal), stored without compression,
/// the fixed time 1980-01-01 00:00:00, no extra fields, no comment, the same creator system on every machine. The same entries give
/// the same bytes everywhere, so the same source gives the same hash. There is no folder entry; a name such as <c>i18n/de.json</c>
/// carries its folder.
/// </summary>
public static class StoredZipWriter
{
    private const uint LocalHeaderSignature = 0x04034b50;
    private const uint CentralHeaderSignature = 0x02014b50;
    private const uint EndSignature = 0x06054b50;
    private const ushort VersionNeeded = 20;
    private const ushort VersionMadeBy = 20;
    private const ushort Utf8Flag = 0x0800;
    private const ushort StoredMethod = 0;
    private const ushort FixedTime = 0;
    private const ushort FixedDate = 0x0021;
    private const uint CrcPolynomial = 0xEDB88320;
    private const int CrcTableSize = 256;
    private const int ByteBits = 8;

    private static readonly uint[] CrcTable = BuildCrcTable();

    /// <param name="entries">The file entries by name, with '/' as the folder separator</param>
    public static byte[] Build(IReadOnlyDictionary<string, byte[]> entries)
    {
        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer, Encoding.UTF8, leaveOpen: true);
        var central = new List<(byte[] Name, uint Crc, uint Size, uint Offset)>();
        foreach (var name in entries.Keys.Order(StringComparer.Ordinal))
        {
            var content = entries[name];
            var nameBytes = Encoding.UTF8.GetBytes(name);
            var crc = Crc32(content);
            central.Add((nameBytes, crc, (uint)content.Length, (uint)buffer.Position));
            writer.Write(LocalHeaderSignature);
            writer.Write(VersionNeeded);
            writer.Write(Utf8Flag);
            writer.Write(StoredMethod);
            writer.Write(FixedTime);
            writer.Write(FixedDate);
            writer.Write(crc);
            writer.Write((uint)content.Length);
            writer.Write((uint)content.Length);
            writer.Write((ushort)nameBytes.Length);
            writer.Write((ushort)0);
            writer.Write(nameBytes);
            writer.Write(content);
        }

        var centralStart = (uint)buffer.Position;
        foreach (var (nameBytes, crc, size, offset) in central)
        {
            writer.Write(CentralHeaderSignature);
            writer.Write(VersionMadeBy);
            writer.Write(VersionNeeded);
            writer.Write(Utf8Flag);
            writer.Write(StoredMethod);
            writer.Write(FixedTime);
            writer.Write(FixedDate);
            writer.Write(crc);
            writer.Write(size);
            writer.Write(size);
            writer.Write((ushort)nameBytes.Length);
            writer.Write((ushort)0);
            writer.Write((ushort)0);
            writer.Write((ushort)0);
            writer.Write((ushort)0);
            writer.Write(0u);
            writer.Write(offset);
            writer.Write(nameBytes);
        }

        var centralSize = (uint)buffer.Position - centralStart;
        writer.Write(EndSignature);
        writer.Write((ushort)0);
        writer.Write((ushort)0);
        writer.Write((ushort)central.Count);
        writer.Write((ushort)central.Count);
        writer.Write(centralSize);
        writer.Write(centralStart);
        writer.Write((ushort)0);
        writer.Flush();
        return buffer.ToArray();
    }

    private static uint Crc32(byte[] data)
    {
        var crc = uint.MaxValue;
        foreach (var value in data)
        {
            crc = CrcTable[(crc ^ value) & 0xFF] ^ (crc >> ByteBits);
        }

        return ~crc;
    }

    private static uint[] BuildCrcTable()
    {
        var table = new uint[CrcTableSize];
        for (uint index = 0; index < CrcTableSize; index++)
        {
            var value = index;
            for (var bit = 0; bit < ByteBits; bit++)
            {
                value = (value & 1) != 0 ? (value >> 1) ^ CrcPolynomial : value >> 1;
            }

            table[index] = value;
        }

        return table;
    }
}
