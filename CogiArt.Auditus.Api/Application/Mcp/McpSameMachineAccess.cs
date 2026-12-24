// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Application.Mcp;

/// <summary>
/// Whether this installation runs with MCP for programs on the same server: the third state between MCP on the owner's computer (local
/// mode) and MCP off (internet mode). It is fixed at the start and on only when <c>Auditus:Mcp:AllowFromSameMachine</c> is set, MCP is
/// not forbidden by <c>Auditus:Mcp:Allowed</c>, and the installation runs in the internet mode behind a proxy on its unix domain socket.
/// </summary>
/// <param name="IsOn">True when MCP may be switched on, tokens may be created and <c>/mcp</c> answers programs on the same server</param>
public sealed record McpSameMachineAccess(bool IsOn);
