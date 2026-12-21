// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Assistant.Skills;
using CogiArt.Auditus.Api.Domain.Models.Assistant;

namespace CogiArt.Auditus.Api.Application.Interfaces;

/// <summary>
/// The one door of the action skills: a checked request is proposed to the owner (stored, a card is shown) or, for the few direct
/// actions, run at once. The result is what the model is told.
/// </summary>
public interface IAssistantActionProposer
{
    Task<SkillResult> ProposeAsync(AssistantActionRequest request, CancellationToken cancellationToken);
}
