// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Starts a new link of a WhatsApp or Signal account.
/// </summary>
/// <param name="Input">The validated body</param>
public sealed record StartLinkCommand(StartLinkInput Input) : IRequest<StartLinkOutcome>;
