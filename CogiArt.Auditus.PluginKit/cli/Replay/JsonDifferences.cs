// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;

namespace CogiArt.Auditus.PluginKit.Cli.Replay;

/// <summary>
/// Compares an expected and an actual JSON value and lists every difference with its place, one sentence each. The order of object
/// keys does not matter; the order of array items does.
/// </summary>
public static class JsonDifferences
{
    private const int ShownChars = 160;
    private const string Ellipsis = "...";
    private const string Root = "result";

    /// <param name="expected">What the recording expects</param>
    /// <param name="actual">What the run returned</param>
    public static IReadOnlyList<string> Between(JsonNode? expected, JsonNode? actual)
    {
        var differences = new List<string>();
        Compare(expected, actual, Root, differences);
        return differences;
    }

    private static void Compare(JsonNode? expected, JsonNode? actual, string place, List<string> differences)
    {
        switch (expected, actual)
        {
            case (JsonObject wanted, JsonObject got):
                foreach (var key in wanted.Select(pair => pair.Key).Concat(got.Select(pair => pair.Key)).Distinct(StringComparer.Ordinal))
                {
                    var inner = place + "." + key;
                    if (!got.ContainsKey(key))
                    {
                        differences.Add($"{inner}: expected {Show(wanted[key])}, but the result has no such value.");
                    }
                    else if (!wanted.ContainsKey(key))
                    {
                        differences.Add($"{inner}: the recording does not expect it, but the result has {Show(got[key])}.");
                    }
                    else
                    {
                        Compare(wanted[key], got[key], inner, differences);
                    }
                }

                break;
            case (JsonArray wanted, JsonArray got):
                if (wanted.Count != got.Count)
                {
                    differences.Add($"{place}: expected {wanted.Count} item(s), got {got.Count}.");
                }

                for (var index = 0; index < Math.Min(wanted.Count, got.Count); index++)
                {
                    Compare(wanted[index], got[index], $"{place}[{index}]", differences);
                }

                break;
            default:
                if (!string.Equals(Canonical(expected), Canonical(actual), StringComparison.Ordinal))
                {
                    differences.Add($"{place}: expected {Show(expected)}, got {Show(actual)}.");
                }

                break;
        }
    }

    private static string Canonical(JsonNode? node) => node is null ? "null" : RecordingReader.Text(node);

    private static string Show(JsonNode? node)
    {
        var text = Canonical(node);
        return text.Length > ShownChars ? text[..ShownChars] + Ellipsis : text;
    }
}
