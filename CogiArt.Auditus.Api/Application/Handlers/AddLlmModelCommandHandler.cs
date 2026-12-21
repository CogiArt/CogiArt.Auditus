// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Adds an enabled model of a stored provider. It does not become the default by itself.
/// </summary>
/// <param name="repository">Reads providers and models, stores the model</param>
public sealed class AddLlmModelCommandHandler(ILlmSettingsRepository repository)
    : IRequestHandler<AddLlmModelCommand, AddLlmModelResult>
{
    public async Task<AddLlmModelResult> Handle(AddLlmModelCommand request, CancellationToken cancellationToken)
    {
        var input = request.Input;
        var modelId = input.ModelId.Trim();

        if (await repository.FindProviderAsync(input.ProviderId, cancellationToken) is null)
        {
            return AddLlmModelResult.UnknownProvider;
        }

        if (await repository.FindModelAsync(modelId, cancellationToken) is not null)
        {
            return AddLlmModelResult.DuplicateModelId;
        }

        await repository.AddModelAsync(
            new LlmModelSetting
            {
                Id = Guid.NewGuid(),
                ModelId = modelId,
                ModelName = input.ModelName.Trim(),
                ApiModelId = input.ApiModelId.Trim(),
                ProviderId = input.ProviderId,
                IsEnabled = true,
                IsDefault = false,
            },
            cancellationToken);
        return AddLlmModelResult.Added;
    }
}
