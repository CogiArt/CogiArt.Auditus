// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Constants;

/// <summary>
/// The fixed numbers and words of Distill's MCP tools and call log on top of the MCP area of Klacks.Common (which brings the tokens,
/// their sign-in, the brakes and the call limits per minute): the token prefix and server name the library uses for Distill, how long
/// the call log is kept and how far its count per token looks back, how long and how large the pseudonym map of one token may grow
/// before a new one begins, how long a second call of the same token waits and how long a call may run, the sweep interval of the call
/// log, the word for a tool name the token cannot call, the address form and type of the knowledge resources and the first protocol
/// version of the modern era.
/// </summary>
public static class McpDefaults
{
    public const string TokenPrefix = "distill_mcp_";
    public const string ServerName = "klacks-distill";

    public const int CallLogRetentionDays = 30;
    public const int CallCountWindowDays = 30;

    public const int PseudonymMapLifetimeHours = 24;
    public const int MaxPseudonymMapTokens = 20_000;
    public const int PseudonymOrdinalHeadroom = 500;

    public const int CallGateWaitSeconds = 5;
    public const int CallTimeoutSeconds = 30;
    public const int CallLogSweepIntervalHours = 24;

    public const string UnknownToolName = "unknown";
    public const string KnowledgeUriPrefix = "distill://knowledge/";
    public const string KnowledgeMimeType = "text/markdown";
    public const string FirstModernProtocolVersion = "2026-07-28";
}
