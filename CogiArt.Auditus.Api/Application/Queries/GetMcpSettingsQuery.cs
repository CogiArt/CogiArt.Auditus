// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Queries;

/// <summary>
/// Reads the MCP main switch and whether the server configuration allows MCP at all.
/// </summary>
public sealed record GetMcpSettingsQuery : IRequest<McpSettingsSummary>;
