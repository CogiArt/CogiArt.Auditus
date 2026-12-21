// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Queries;

/// <summary>
/// Lists the owner's sender block rules with their hit counters, newest first.
/// </summary>
public sealed record ListSenderBlockRulesQuery : IRequest<IReadOnlyList<SenderBlockRuleSummary>>;
