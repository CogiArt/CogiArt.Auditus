// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Deletes a stored LLM model; the default model is refused.
/// </summary>
/// <param name="ModelId">Model id of the stored model</param>
public sealed record DeleteLlmModelCommand(string ModelId) : IRequest<DeleteLlmModelResult>;
