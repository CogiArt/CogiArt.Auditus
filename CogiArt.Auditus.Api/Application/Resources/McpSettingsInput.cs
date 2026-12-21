// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// The new state of the MCP main switch.
/// </summary>
public sealed class McpSettingsInput
{
    public bool Enabled { get; set; }
}
