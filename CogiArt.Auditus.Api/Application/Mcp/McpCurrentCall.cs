// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Application.Mcp;

/// <summary>
/// The MCP call of the current request scope, as the request filter that records it began it (scoped): its protocol era and the report
/// an Auditus tool fills with its own outcome, tool name and result length. Outside a recorded call the era is the legacy one and there
/// is no report.
/// </summary>
public sealed class McpCurrentCall
{
    public McpProtocolEra Era { get; private set; } = McpProtocolEra.Legacy;

    public McpCallReport? Report { get; private set; }

    /// <summary>What the tool of this call hands back beside its result.</summary>
    public JsonObject? ReadableNames { get; set; }

    /// <param name="era">The protocol era of the request</param>
    /// <param name="report">The report of the call log row of this call</param>
    public void Begin(McpProtocolEra era, McpCallReport report)
    {
        Era = era;
        Report = report;
        ReadableNames = null;
    }
}
