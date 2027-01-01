// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// The pseudonyms of one turn, or of one MCP token's calls one at a time, in memory only and never stored. Pattern values (mail, phone,
/// web address, IBAN, AHV, reference) are numbered per kind in order of first appearance; a name entry gets one number from the same
/// counter as the names, the first time it is emitted, and from then on its whole name and its name parts can be restored. A name
/// entry is known by its surface (ordinal), not by the object, so a dictionary built again for a later call gives the same person the
/// same number; a name part the entry carries that was not minted yet is minted when the entry is emitted again. A token is restored
/// only when this map minted it, so a code the model invents, or one the owner typed, is unknown. When a kind runs out of numbers the
/// map throws <see cref="PseudonymOrdinalLimitException"/>; <see cref="HighestCount"/> lets a caller that keeps the map start a new
/// one before that. A map may begin its numbers anywhere (<c>startOffset</c>) and counts round the four digits, so it gives out as
/// many numbers from every start. It notes which tokens were written since <see cref="BeginUse"/>. The map is not thread-safe: one turn uses it one step at a time. Its string form prints a count and never a value.
/// </summary>

using System.Globalization;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Domain.Services.Assistant.Pseudonymization;

public sealed class PseudonymMap
{
    private readonly Dictionary<(PseudonymKind Kind, string Value), int> _patternOrdinals = new();
    private readonly Dictionary<string, int> _entryOrdinals = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _reverse = new(StringComparer.Ordinal);
    private readonly List<(string Token, string Surface)> _minted = [];
    private readonly int[] _counters = new int[Enum.GetValues<PseudonymKind>().Length];

    private readonly List<string> _used = [];
    private readonly HashSet<string> _usedSet = new(StringComparer.Ordinal);
    private readonly int _startOffset;

    /// <param name="startOffset">How far the first number of every kind is from 1</param>
    public PseudonymMap(int startOffset = 0) => _startOffset = startOffset;

    public int TokenCount => _reverse.Count;

    public int HighestCount => _counters.Max();

    /// <summary>The tokens written since <see cref="BeginUse"/>, in the order they were first written.</summary>
    internal IReadOnlyList<string> Used => _used;

    internal void BeginUse()
    {
        _used.Clear();
        _usedSet.Clear();
    }

    public string TokenFor(PseudonymKind kind, string value)
    {
        if (!_patternOrdinals.TryGetValue((kind, value), out var ordinal))
        {
            ordinal = NextOrdinal(kind);
            _patternOrdinals[(kind, value)] = ordinal;
            Mint(Token(kind, ordinal), value);
        }

        return Use(Token(kind, ordinal));
    }

    public string TokenFor(PseudonymEntry entry, int partNumber)
    {
        if (!_entryOrdinals.TryGetValue(entry.Surface, out var ordinal))
        {
            ordinal = NextOrdinal(PseudonymKind.Name);
            _entryOrdinals[entry.Surface] = ordinal;
            Mint(Token(PseudonymKind.Name, ordinal), entry.Surface);
        }

        var baseToken = Token(PseudonymKind.Name, ordinal);
        foreach (var (number, word) in entry.Parts)
        {
            var partToken = PartToken(baseToken, number);
            if (!_reverse.ContainsKey(partToken))
            {
                Mint(partToken, word);
            }
        }

        return Use(partNumber == 0 ? baseToken : PartToken(baseToken, partNumber));
    }

    public bool TryRestore(string canonicalToken, out string surface) => _reverse.TryGetValue(canonicalToken, out surface!);

    /// <summary>
    /// Whether a number can come from a map at all: one that begins at 1 never gets past the leading zero, while the numbers of an
    /// earlier map or of another key may stand anywhere when the maps begin anywhere.
    /// </summary>
    /// <param name="digits">The four digits of a token</param>
    internal bool IsPlausibleNumber(string digits) => _startOffset != 0 || PseudonymTokenShape.StartsWithZero(digits);

    internal IReadOnlyList<(string Token, string Surface)> Minted => _minted;

    public override string ToString() => $"{nameof(PseudonymMap)} (tokens = {TokenCount})";

    private string Use(string token)
    {
        if (_usedSet.Add(token))
        {
            _used.Add(token);
        }

        return token;
    }

    private void Mint(string token, string surface)
    {
        _reverse[token] = surface;
        _minted.Add((token, surface));
    }

    private int NextOrdinal(PseudonymKind kind)
    {
        var count = ++_counters[(int)kind];
        if (count > PseudonymDefaults.MaxOrdinal)
        {
            throw new PseudonymOrdinalLimitException();
        }

        return (_startOffset + count - 1) % PseudonymDefaults.MaxOrdinal + 1;
    }

    private static string PartToken(string baseToken, int partNumber) =>
        baseToken + PseudonymDefaults.TokenSeparator + partNumber.ToString(CultureInfo.InvariantCulture);

    private static string Token(PseudonymKind kind, int ordinal) =>
        PseudonymDefaults.PrefixOf(kind) + PseudonymDefaults.TokenSeparator + ordinal.ToString(PseudonymDefaults.OrdinalFormat, CultureInfo.InvariantCulture);
}
