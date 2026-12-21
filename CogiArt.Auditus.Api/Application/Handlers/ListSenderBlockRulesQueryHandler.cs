// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Queries;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Lists the owner's sender block rules with their hit counters, newest first.
/// </summary>
/// <param name="rules">Stores the rules</param>
public sealed class ListSenderBlockRulesQueryHandler(ISenderBlockRuleRepository rules)
    : IRequestHandler<ListSenderBlockRulesQuery, IReadOnlyList<SenderBlockRuleSummary>>
{
    public async Task<IReadOnlyList<SenderBlockRuleSummary>> Handle(ListSenderBlockRulesQuery request, CancellationToken cancellationToken) =>
        (await rules.ListAsync(cancellationToken)).Select(SenderBlockInputRule.SummaryOf).ToList();
}
