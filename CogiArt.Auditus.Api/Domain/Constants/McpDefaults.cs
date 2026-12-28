// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Domain.Constants;

/// <summary>
/// The fixed numbers and words of Auditus' MCP tools and call log on top of the MCP area of CogiArt.Common (which brings the tokens,
/// their sign-in, the brakes and the call limits per minute): the token prefixes (a server in the internet mode has its own) and
/// server name the library uses for Auditus, the key and token label of the one app root may connect, how long
/// the call log is kept and how far its count per token looks back, how long and how large the pseudonym map of one token may grow
/// before a new one begins, how long a second call of the same token waits and how long a call may run, the sweep interval of the call
/// log, the word for a tool name the token cannot call, the address form and type of the knowledge resources and the first protocol
/// version of the modern era.
/// </summary>
public static class McpDefaults
{
    public const string TokenPrefix = "auditus_mcp_";
    public const string ServerTokenPrefix = "auditus_server_mcp_";
    public const string ServerName = "cogiart-auditus";

    public const string RatioApp = "ratio";
    public const string RatioLabel = "Ratio";

    public const string ReadableNamesMetaKey = "cogiart.com/readable-names";
    public const int MaxReadableNames = 200;

    /// <summary>The kinds of token whose values go beside a result to Ratio. A further kind is added here and nowhere else.</summary>
    public static readonly IReadOnlyList<PseudonymKind> ReadableKinds = [PseudonymKind.Name];

    public const int CallLogRetentionDays = 30;
    public const int CallCountWindowDays = 30;

    public const int PseudonymMapLifetimeHours = 24;
    public const int MaxPseudonymMapTokens = 20_000;
    public const int PseudonymOrdinalHeadroom = 500;

    public const int CallGateWaitSeconds = 5;
    public const int CallTimeoutSeconds = 30;
    public const int CallLogSweepIntervalHours = 24;

    public const string UnknownToolName = "unknown";
    public const string KnowledgeUriPrefix = "auditus://knowledge/";
    public const string KnowledgeMimeType = "text/markdown";
    public const string FirstModernProtocolVersion = "2026-07-28";
}
