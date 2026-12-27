// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Takes over one model of the other app, read anew, only when provider, address and model are still the ones the owner confirmed.
/// Stores the protected key of that provider alone and writes the sign-in log row of a new endpoint.
/// </summary>
/// <param name="house">Reads the other app</param>
/// <param name="selections">Stores the choice</param>
/// <param name="protector">Encrypts the key</param>
/// <param name="events">Writes the sign-in log row</param>
/// <param name="clock">Dates the choice</param>
public sealed class UseSharedAiCommandHandler(
    IHouseAiReader house, ISharedAiSelectionRepository selections, ISecretProtector protector, SignInEventRecorder events,
    TimeProvider clock) : IRequestHandler<UseSharedAiCommand, UseSharedAiResult>
{
    public async Task<UseSharedAiResult> Handle(UseSharedAiCommand request, CancellationToken cancellationToken)
    {
        var read = await house.ReadAsync(cancellationToken);
        if (read.Outcome != HouseAiOutcome.Content || read.LinkId is not { } linkId)
        {
            return UseSharedAiResult.NotAvailable;
        }

        var input = request.Input;
        var provider = read.Providers.FirstOrDefault(known => known.ProviderId == input.ProviderId);
        var model = provider?.Models.FirstOrDefault(known => known.ModelId == input.ModelId && known.ApiModelId == input.ApiModelId);
        if (provider is null || model is null || provider.BaseUrl != input.Address
            || (provider.RequiresApiKey && string.IsNullOrWhiteSpace(provider.ApiKey)))
        {
            return UseSharedAiResult.OfferChanged;
        }

        var key = provider.RequiresApiKey ? provider.ApiKey : null;
        if (ProviderBaseUrlRule.Normalize(provider.BaseUrl, provider.RequiresApiKey, key is not null) is null)
        {
            return UseSharedAiResult.AddressNotAllowed;
        }

        await selections.ReplaceAsync(
            new SharedAiSelection
            {
                LinkId = linkId,
                ProviderId = provider.ProviderId,
                ProviderName = provider.ProviderName,
                BaseUrl = provider.BaseUrl!,
                ApiVersion = provider.ApiVersion,
                RequiresApiKey = provider.RequiresApiKey,
                ProtectedApiKey = key is null ? null : protector.Protect(key),
                ModelId = model.ModelId,
                ModelName = model.ModelName,
                ApiModelId = model.ApiModelId,
                ChangedUtc = clock.GetUtcNow().UtcDateTime,
                ConfirmedUtc = clock.GetUtcNow().UtcDateTime,
            },
            cancellationToken);
        await events.RecordAsync(
            SignInEventKind.LlmProviderEndpointChanged, SignInEventOutcome.Succeeded, null, request.Device, request.SessionId);
        return UseSharedAiResult.Done;
    }
}
