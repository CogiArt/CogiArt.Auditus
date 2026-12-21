// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Runs the model update; the answer is null when another update is running.
/// </summary>
/// <param name="ProviderId">Only this provider is updated (it must be enabled); null updates every enabled provider</param>
public sealed record SyncLlmModelsCommand(string? ProviderId = null) : IRequest<LlmModelSyncResult?>;
