// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Runs one pass on demand. The result is null when another pass is already running.
/// </summary>
public sealed record RunPipelineCommand : IRequest<PipelineRunResult?>;
