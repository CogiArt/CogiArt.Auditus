// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Application.Options;

/// <summary>
/// The section <c>Auditus:Mcp</c>. <see cref="Allowed"/> is the installation's hard switch: when false, external AI tools can never be
/// switched on. <see cref="AllowedOrigins"/> lists the browser origins that may call the MCP endpoint; empty means none.
/// </summary>
public sealed class McpOptions
{
    public const string SectionName = "Auditus:Mcp";

    public bool Allowed { get; set; } = true;

    public string[] AllowedOrigins { get; set; } = [];
}
