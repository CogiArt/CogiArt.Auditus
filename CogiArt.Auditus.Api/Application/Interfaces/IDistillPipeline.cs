// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Api.Application.Interfaces;

public interface IDistillPipeline
{
    Task<PipelineRunResult> RunOnceAsync(CancellationToken cancellationToken);
}
