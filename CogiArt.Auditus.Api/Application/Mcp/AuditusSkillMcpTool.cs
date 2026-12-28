// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Mcp.Tools;
using CogiArt.Auditus.Api.Application.Assistant.Skills;
using CogiArt.Auditus.Api.Application.Interfaces;

namespace CogiArt.Auditus.Api.Application.Mcp;

/// <summary>
/// One read skill of the assistant as an MCP tool of the library: its name, description and input schema as the chat offers it, with
/// the hints of a read-only tool that changes nothing and reaches nothing outside Auditus. A call runs through
/// <see cref="McpSkillCallHandler"/> with the token's id, its masking (from its scope) and the protocol era of the request, tells the
/// call log how it ended (<see cref="McpCurrentCall"/>) and answers the masked data (framed and capped by the library) or the error body.
/// </summary>
/// <param name="skill">The skill the tool stands for</param>
/// <param name="calls">Runs the call</param>
/// <param name="current">The recorded call of this request scope</param>
public sealed class AuditusSkillMcpTool(IAssistantSkill skill, McpSkillCallHandler calls, McpCurrentCall current) : IKcMcpTool
{
    private static readonly McpToolHints ReadOnlyHints = new(ReadOnly: true, Destructive: false, Idempotent: true, OpenWorld: false);

    public McpToolDescriptor Descriptor { get; } =
        new(skill.Name, skill.Description, AssistantSkillSchemaBuilder.InputSchema(skill), ReadOnlyHints);

    public async Task<McpToolResult> CallAsync(McpToolCall call, CancellationToken cancellationToken)
    {
        var result = await calls.CallAsync(McpCallContext.Of(call.Caller, current.Era), skill, call.Arguments, cancellationToken);
        if (current.Report is { } report)
        {
            report.Outcome = result.Outcome;
            report.Tool = result.Tool;
            report.ReportedByTool = true;
        }

        current.ReadableNames = result.ReadableNames;
        return new McpToolResult(result.IsError, result.Data);
    }
}
