// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Constants;

/// <summary>
/// The two scopes of an MCP token, the library's app-defined words for what Auditus' results show to the tool: <see cref="Masked"/>
/// (default) replaces names, addresses and phone numbers by placeholders, <see cref="Unmasked"/> shows the real values and is given only
/// with the owner's explicit confirmation (<see cref="NeedConfirmation"/>). Only exactly <see cref="Unmasked"/> switches the masking
/// off; any other value, none included, masks (<see cref="IsMasked"/>).
/// </summary>
public static class McpScopes
{
    public const string Masked = "masked";
    public const string Unmasked = "unmasked";

    public static readonly IReadOnlyList<string> All = [Masked, Unmasked];

    public static readonly IReadOnlyList<string> NeedConfirmation = [Unmasked];

    /// <param name="scope">The scope of the calling token, null when it has none</param>
    public static bool IsMasked(string? scope) => !string.Equals(scope, Unmasked, StringComparison.Ordinal);
}
