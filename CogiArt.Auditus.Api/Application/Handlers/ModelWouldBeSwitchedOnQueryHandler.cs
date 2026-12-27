// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Queries;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// True for a stored model that is switched off; false for an unknown one.
/// </summary>
/// <param name="repository">Reads the model</param>
public sealed class ModelWouldBeSwitchedOnQueryHandler(ILlmSettingsRepository repository)
    : IRequestHandler<ModelWouldBeSwitchedOnQuery, bool>
{
    public async Task<bool> Handle(ModelWouldBeSwitchedOnQuery request, CancellationToken cancellationToken) =>
        await repository.FindModelAsync(request.ModelId, cancellationToken) is { IsEnabled: false };
}
