// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// The checked field values of a channel plugin account, split into the non-secret settings (the host field included) and the secret
/// values, with the normalised host; or the field to blame. The string form shows no value.
/// </summary>
/// <param name="Settings">The non-secret values by key</param>
/// <param name="Secrets">The secret values by key</param>
/// <param name="Host">The normalised host field value, empty without one</param>
/// <param name="Invalid">True when a value was refused</param>
/// <param name="Field">The key of the refused field, or null when no single field is to blame</param>
public sealed record PluginAccountValues(
    IReadOnlyDictionary<string, string> Settings, IReadOnlyDictionary<string, string> Secrets, string Host, bool Invalid, string? Field)
{
    public static PluginAccountValues Refused(string? field) =>
        new(new Dictionary<string, string>(), new Dictionary<string, string>(), string.Empty, true, field);

    private bool PrintMembers(System.Text.StringBuilder builder)
    {
        builder.Append(nameof(Invalid)).Append(" = ").Append(Invalid);
        return true;
    }
}
