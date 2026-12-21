// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Deletes the whole assistant history at the owner's request.
/// </summary>
public sealed record ClearAssistantHistoryCommand : IRequest;
