// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.ChannelPlugins;

/// <summary>
/// The decrypted values of an account's secret fields, by field key. Only the host's credential injection reads them; the string
/// form never shows a key or a value, and no value is ever handed to the script.
/// </summary>
public sealed class PluginSecretValues
{
    private const string Printed = "PluginSecretValues";

    private readonly Dictionary<string, string> _values;

    /// <param name="values">The secret values by field key</param>
    public PluginSecretValues(IReadOnlyDictionary<string, string> values)
    {
        _values = new Dictionary<string, string>(values, StringComparer.Ordinal);
    }

    public static PluginSecretValues None { get; } = new(new Dictionary<string, string>());

    /// <summary>
    /// The value of a secret field, or null.
    /// </summary>
    /// <param name="key">The field key</param>
    internal string? ValueOf(string key) => _values.GetValueOrDefault(key);

    internal IEnumerable<string> Values => _values.Values;

    internal IReadOnlyDictionary<string, string> ByKey => _values;

    public override string ToString() => Printed;
}
