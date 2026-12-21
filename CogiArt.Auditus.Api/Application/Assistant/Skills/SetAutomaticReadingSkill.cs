// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Assistant.Actions;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models.Assistant;

namespace CogiArt.Auditus.Api.Application.Assistant.Skills;

/// <summary>
/// Proposes to switch automatic reading on or off; the owner confirms. A missing or unreadable enabled counts as true (on is the
/// normal state).
/// </summary>
/// <param name="proposer">Proposes the action</param>
public sealed class SetAutomaticReadingSkill(IAssistantActionProposer proposer) : IAssistantActionSkill
{
    private const bool WhenMissing = true;

    private const string Text =
        "Propose to switch automatic reading on or off (whether Auditus reads all enabled accounts by itself at the set interval). Nothing changes until the owner confirms on the card or answers yes.";

    public string Name => AssistantSkillNames.SetAutomaticReading;

    public string Description => Text;

    public IReadOnlyList<SkillParameter> Parameters =>
    [
        new SkillParameter(AssistantSkillParameterNames.Enabled, "true reads automatically, false only when the owner starts a pass.", SkillParameterType.Boolean, Required: true),
    ];

    public bool IsReadOnly => false;

    public McpExposure McpExposure => McpExposure.Propose;

    public AssistantActionKind ActionKind => AssistantActionKind.AutomaticReading;

    public Task<SkillResult> ExecuteAsync(IReadOnlyDictionary<string, object?> parameters, CancellationToken cancellationToken)
    {
        var enabled = SkillParameterReader.Read(parameters, AssistantSkillParameterNames.Enabled, WhenMissing);
        return proposer.ProposeAsync(new AssistantActionRequest(ActionKind, [], AssistantActionFlag.Of(enabled)), cancellationToken);
    }
}
