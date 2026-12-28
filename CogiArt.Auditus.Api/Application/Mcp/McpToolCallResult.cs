// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Application.Mcp;

/// <summary>
/// What one tool call answers to the connected tool, before the library frames and caps it: the data (the masked result, or the error
/// body), whether it is an error, how the call ended for the call log, the tool name for the log and whether the call was masked. A
/// failure carries a fixed code. The string form leaves the data out.
/// </summary>
/// <param name="Data">The masked result, or the error body of a failure</param>
/// <param name="IsError">True when the call failed</param>
/// <param name="Outcome">How the call ended, as a code</param>
/// <param name="Tool">The catalogue name of the skill</param>
/// <param name="Masked">True when the token's results are masked</param>
public sealed record McpToolCallResult(JsonNode? Data, bool IsError, McpCallOutcome Outcome, string Tool, bool Masked)
{
    private static readonly JsonSerializerOptions ErrorJson = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>The values that go beside the result and never into it; null when this caller gets none.</summary>
    public JsonObject? ReadableNames { get; init; }

    public static McpToolCallResult Failure(
        string code, McpCallOutcome outcome, string tool, bool masked, IReadOnlyList<string>? details = null, string? message = null) =>
        new(JsonSerializer.SerializeToNode(new McpErrorBody(code, details ?? [], message), ErrorJson), true, outcome, tool, masked);

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(IsError)).Append(" = ").Append(IsError).Append(", ");
        builder.Append(nameof(Outcome)).Append(" = ").Append(Outcome).Append(", ");
        builder.Append(nameof(Tool)).Append(" = ").Append(Tool);
        return true;
    }
}
