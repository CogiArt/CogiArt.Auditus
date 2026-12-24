// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// The MCP main switch as the web UI sees it.
/// </summary>
/// <param name="Enabled">Whether external AI tools may use the MCP endpoint (off when nothing is stored)</param>
/// <param name="AllowedByConfiguration">False when the installation's configuration forbids MCP altogether</param>
/// <param name="InternetMode">True when the installation runs in the internet mode: MCP from other computers stays off until its own sign-in (OAuth) exists</param>
/// <param name="SameMachineOnly">True when the internet mode has MCP on for programs on the same server only</param>
public sealed record McpSettingsSummary(bool Enabled, bool AllowedByConfiguration, bool InternetMode, bool SameMachineOnly);
