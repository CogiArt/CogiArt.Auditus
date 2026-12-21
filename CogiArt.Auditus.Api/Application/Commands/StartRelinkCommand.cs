// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Starts a re-link of an existing linked-device account that needs one.
/// </summary>
/// <param name="AccountId">The account to re-link</param>
/// <param name="Input">The validated body</param>
public sealed record StartRelinkCommand(Guid AccountId, RelinkInput Input) : IRequest<StartLinkOutcome>;
