// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Assistant.Skills;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// An action skill double (not read-only, declares <see cref="McpExposure.Propose"/>) that answers a fixed success, so a test can show
/// that no token reaches it over MCP.
/// </summary>
/// <param name="name">The skill name</param>
internal sealed class ConfigurableActionSkill(string name) : IAssistantActionSkill
{
    public string Name => name;

    public string Description => "A configurable action skill.";

    public IReadOnlyList<SkillParameter> Parameters => [];

    public bool IsReadOnly => false;

    public McpExposure McpExposure => McpExposure.Propose;

    public AssistantActionKind ActionKind => AssistantActionKind.FetchNow;

    public Task<SkillResult> ExecuteAsync(IReadOnlyDictionary<string, object?> arguments, CancellationToken cancellationToken) =>
        Task.FromResult(SkillResult.Ok(new { Done = true }));
}
