// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Assistant.Actions;
using CogiArt.Auditus.Api.Application.Assistant.Resources;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Queries;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Reads the action log (the assistant's actions and saved settings) within the retention time, newest first, at most
/// <see cref="AssistantDefaults.MaxHistoryItemsRead"/> entries. No undo is offered for a change of the voice while the voice is chosen
/// in the shared settings.
/// </summary>
/// <param name="repository">Reads the audit</param>
/// <param name="house">The voice of the shared settings</param>
public sealed class ListAssistantActionsQueryHandler(IAssistantActionLogRepository repository, IHouseVoice house)
    : IRequestHandler<ListAssistantActionsQuery, IReadOnlyList<AssistantActionLogItem>>
{
    public async Task<IReadOnlyList<AssistantActionLogItem>> Handle(ListAssistantActionsQuery request, CancellationToken cancellationToken)
    {
        var entries = await repository.ListAsync(AssistantDefaults.MaxHistoryItemsRead, cancellationToken);
        var voiceAtHouse = await house.CurrentAsync(cancellationToken) is not null;
        return entries.Select(entry => new AssistantActionLogItem(
                entry.Id, entry.CreatedUtc, entry.Kind, entry.Origin, entry.Outcome, entry.TargetCount, entry.TargetIds,
                entry.BeforeValue, entry.AfterValue, entry.UndoneBy is not null,
                AssistantActionUndoRule.CanTry(entry) && !(voiceAtHouse && entry.Kind == AssistantActionKind.ReplyVoice)))
            .ToList();
    }
}
