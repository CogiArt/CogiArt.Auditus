// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Queries;

/// <summary>
/// Tells whether a change of a chat account's processing would let content reach an AI that does not reach it now.
/// </summary>
/// <param name="AccountId">The account</param>
/// <param name="Mode">The wanted processing mode</param>
/// <param name="IncludeBotMessages">The wanted switch for messages from bots and apps; null keeps the stored one</param>
public sealed record ProcessingModeSendsMoreToAiQuery(Guid AccountId, SourceProcessingMode Mode, bool? IncludeBotMessages)
    : IRequest<bool>;
