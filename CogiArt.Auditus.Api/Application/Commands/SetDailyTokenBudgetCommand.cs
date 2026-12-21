// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Changes the daily token budget only (0 switches the AI off) and returns the effective budget before the change.
/// </summary>
/// <param name="DailyTokenBudget">The new budget, from 0 to the maximum</param>
public sealed record SetDailyTokenBudgetCommand(int DailyTokenBudget) : IRequest<int>;
