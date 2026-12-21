// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Checks the pasted user token at Slack and stores a new Slack account for it.
/// </summary>
public sealed record CreateSlackAccountCommand(SlackAccountInput Input) : IRequest<CreateSlackAccountOutcome>;
