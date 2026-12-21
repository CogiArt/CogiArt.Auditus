// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Starts one pass in the background. The result says whether it was started or a pass is already running.
/// </summary>
public sealed record StartPipelinePassCommand : IRequest<StartPipelinePassResult>;
