// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>
/// Checks the choice of the other app's model before a pass. A failing check is logged by its type and never stops the pass.
/// </summary>
/// <param name="inner">The pipeline</param>
/// <param name="check">The check; does nothing while the own providers are used</param>
/// <param name="logger">Logs a failed check</param>
public sealed class SharedAiCheckingPipeline(
    IDistillPipeline inner, SharedAiCheck check, ILogger<SharedAiCheckingPipeline> logger) : IDistillPipeline
{
    public async Task<PipelineRunResult> RunOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            await check.RunAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("The check of the shared AI access failed ({ExceptionType})", exception.GetType().Name);
        }

        return await inner.RunOnceAsync(cancellationToken);
    }
}
