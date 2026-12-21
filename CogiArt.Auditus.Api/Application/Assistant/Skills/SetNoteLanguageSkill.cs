// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models.Assistant;

namespace CogiArt.Auditus.Api.Application.Assistant.Skills;

/// <summary>
/// Proposes the language of new notes; the owner confirms.
/// </summary>
/// <param name="proposer">Proposes the action or runs it when it is direct</param>
public sealed class SetNoteLanguageSkill(IAssistantActionProposer proposer) : IAssistantActionSkill
{
    private const string Text =
        "Propose the language new notes are written in, as a short language code such as de, en, fr or it. It applies from the next pass. Nothing changes until the owner confirms on the card or answers yes.";

    public string Name => AssistantSkillNames.SetNoteLanguage;

    public string Description => Text;

    public IReadOnlyList<SkillParameter> Parameters =>
    [
        new SkillParameter(AssistantSkillParameterNames.Language, "A short language code such as de, en, fr, it or en-GB.", SkillParameterType.String, Required: true),
    ];

    public bool IsReadOnly => false;

    public McpExposure McpExposure => McpExposure.Propose;

    public AssistantActionKind ActionKind => AssistantActionKind.NoteLanguage;

    public Task<SkillResult> ExecuteAsync(IReadOnlyDictionary<string, object?> parameters, CancellationToken cancellationToken)
    {
        var language = SkillParameterReader.Read<string>(parameters, AssistantSkillParameterNames.Language)?.Trim();
        return proposer.ProposeAsync(new AssistantActionRequest(ActionKind, [], language), cancellationToken);
    }
}
