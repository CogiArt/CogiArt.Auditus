// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Mcp.Tools;
using CogiArt.Auditus.Api.Application.Assistant.Skills;
using CogiArt.Auditus.Api.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CogiArt.Auditus.Api.Application.Mcp;

/// <summary>
/// Auditus' MCP tools for the library (<see cref="IKcMcpToolSource"/>): one <see cref="AuditusSkillMcpTool"/> per assistant skill that
/// declares <see cref="McpExposure.Read"/> and is read-only, in catalogue order. A skill that only proposes an action, or is hidden, is no
/// tool for any token, so the library lists it nowhere and answers a call of its name like an unknown name. A new read skill appears
/// here without a change. With an invalid time zone of the installation the skills cannot be built (the clock refuses it); then the
/// source offers no tool, so the host still starts and the owner can sign in and fix the setting, as before the library's start check.
/// </summary>
/// <param name="services">The services of this request scope; the skill catalogue is resolved from them only when the tools are read,
/// because building it can fail on an invalid time zone</param>
/// <param name="calls">Runs a tool call through the chat's check chain</param>
/// <param name="current">The recorded call of this request scope</param>
/// <param name="logger">Receives a fixed warning, with the exception type only, when the skills cannot be built</param>
public sealed class AuditusMcpToolSource(
    IServiceProvider services, McpSkillCallHandler calls, McpCurrentCall current, ILogger<AuditusMcpToolSource> logger)
    : IKcMcpToolSource
{
    private IReadOnlyList<IKcMcpTool>? _tools;

    public IReadOnlyList<IKcMcpTool> Tools => _tools ??= Build();

    private IReadOnlyList<IKcMcpTool> Build()
    {
        try
        {
            return services.GetRequiredService<AssistantSkillCatalogue>().Skills
                .Where(skill => skill.McpExposure == McpExposure.Read && skill.IsReadOnly)
                .Select(skill => (IKcMcpTool)new AuditusSkillMcpTool(skill, calls, current))
                .ToList();
        }
        catch (Exception exception) when (exception is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            logger.LogWarning("The MCP tools are not offered: the skills need a valid time zone ({ExceptionType})", exception.GetType().Name);
            return [];
        }
    }
}
