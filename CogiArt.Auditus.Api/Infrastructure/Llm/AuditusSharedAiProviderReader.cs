// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Application.OwnerNotifications;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;
using Microsoft.Extensions.Options;

namespace CogiArt.Auditus.Api.Infrastructure.Llm;

/// <summary>
/// The library's AppLink port over Auditus' own provider tables: every stored provider with its models, and the key in plain text of
/// each one that is switched on and needs a key; the library decides what travels and seals it. Such a key that cannot be decrypted throws and so fails the whole read: a provider handed over
/// without its key would lose the key in every linked app. While the own door is closed (<see cref="OwnDoor"/>) it counts as locked: no
/// new link code and no switching on of the shared settings; existing links keep fetching and can be ended.
/// </summary>
/// <param name="settings">The stored providers and models</param>
/// <param name="protector">Decrypts the stored keys</param>
/// <param name="administration">The IT lock on the provider settings; no link code is created while it is on</param>
/// <param name="owners">The owner row: whether another app handles the sign-in</param>
/// <param name="deployment">Without an address a linked app could reach (<see cref="EffectiveLinkBaseUrl"/>), no link code is created either</param>
public sealed class AuditusSharedAiProviderReader(
    ILlmSettingsRepository settings, ISecretProtector protector, IOptions<AdministrationOptions> administration,
    IOptions<DeploymentOptions> deployment, IOwnerAccountRepository owners)
    : ISharedAiProviderReader
{
    public async Task<bool> IsLockedAsync(CancellationToken cancellationToken) =>
        administration.Value.ProviderSettingsLocked
        || EffectiveLinkBaseUrl.Of(deployment.Value) is null
        || await owners.FindAsync(cancellationToken) is { } owner && !OwnDoor.IsOpen(owner);

    public async Task<SharedAiProviderSet> ReadAsync(CancellationToken cancellationToken)
    {
        var providers = await settings.ListProvidersAsync(cancellationToken);
        var models = await settings.ListModelsAsync(cancellationToken);
        var byProvider = models.ToLookup(model => model.ProviderId, StringComparer.OrdinalIgnoreCase);
        return new SharedAiProviderSet
        {
            Providers = providers.Select(provider => Shared(provider, byProvider[provider.ProviderId])).ToList(),
            DefaultModelId = models.FirstOrDefault(model => model.IsDefault)?.ModelId,
        };
    }

    private static bool SendsKey(LlmProviderSetting provider) =>
        provider.IsEnabled && provider.RequiresApiKey && !string.IsNullOrEmpty(provider.ProtectedApiKey);

    private SharedAiProvider Shared(LlmProviderSetting provider, IEnumerable<LlmModelSetting> models) => new()
    {
        ProviderId = provider.ProviderId,
        ProviderName = provider.ProviderName,
        ApiKey = SendsKey(provider) ? protector.Unprotect(provider.ProtectedApiKey!) : null,
        BaseUrl = provider.BaseUrl,
        ApiVersion = provider.ApiVersion,
        RequiresApiKey = provider.RequiresApiKey,
        IsEnabled = provider.IsEnabled,
        Priority = provider.Priority,
        Models = models.Select(model => new SharedAiModel
        {
            ModelId = model.ModelId,
            ModelName = model.ModelName,
            ApiModelId = model.ApiModelId,
            IsEnabled = model.IsEnabled,
        }).ToList(),
    };
}
