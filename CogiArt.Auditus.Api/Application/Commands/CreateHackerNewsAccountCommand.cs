// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Checks the user name at the public Hacker News API and stores a new Hacker News account for it.
/// </summary>
public sealed record CreateHackerNewsAccountCommand(HackerNewsAccountInput Input) : IRequest<CreateHackerNewsAccountOutcome>;
