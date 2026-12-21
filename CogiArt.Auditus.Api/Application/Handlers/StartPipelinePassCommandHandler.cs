// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Starts a pass in the background unless one is already running.
/// </summary>
/// <param name="starter">Takes the run gate and runs the pass outside the request</param>
public sealed class StartPipelinePassCommandHandler(IPipelineBackgroundStarter starter)
    : IRequestHandler<StartPipelinePassCommand, StartPipelinePassResult>
{
    public Task<StartPipelinePassResult> Handle(StartPipelinePassCommand request, CancellationToken cancellationToken) =>
        Task.FromResult(starter.TryStart() ? StartPipelinePassResult.Started : StartPipelinePassResult.AlreadyRunning);
}
