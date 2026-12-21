// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Clients;
using CogiArt.Common.Api.Speech.Cloud;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Api.Infrastructure.Llm;

/// <summary>
/// Auditus' cloud recognition providers for the speech area of the CogiArt.Common library: a provider is usable when it is stored,
/// switched on, holds its key (also when it is stored as one that needs none) and passes Auditus' endpoint rule
/// (<see cref="LlmProviderReadiness"/>); nothing is sent to find out. The client is Auditus' guarded <c>cloud-stt</c> client (no
/// redirect, no private address the owner did not approve, no log lines; <see cref="LlmHttpClientSetup.AddCloudSttHttpClient"/>), set
/// to the stored address and key by <see cref="LlmProviderFactory.CreateProvider"/>; the key never passes through the library. A key
/// that cannot be decrypted gives null (the library answers <c>CloudKeyMissing</c>).
/// </summary>
/// <param name="settings">The stored providers</param>
/// <param name="httpClientFactory">Supplies the guarded client of the cloud recognition</param>
/// <param name="providers">Sets the address and the key of a stored provider on the client</param>
public sealed class AuditusCloudSpeechProviderSource(
    ILlmSettingsRepository settings, IHttpClientFactory httpClientFactory, LlmProviderFactory providers) : ICloudSpeechProviderSource
{
    public async Task<IReadOnlySet<string>> ListUsableProviderIdsAsync(CancellationToken cancellationToken)
    {
        var stored = await settings.ListProvidersAsync(cancellationToken);
        return stored.Where(IsUsable).Select(provider => provider.ProviderId).ToHashSet(StringComparer.Ordinal);
    }

    public async Task<HttpClient?> CreateClientAsync(string providerId, CancellationToken cancellationToken)
    {
        var provider = await settings.ReadProviderAsync(providerId, cancellationToken);
        if (provider is null || !IsUsable(provider))
        {
            return null;
        }

        var client = httpClientFactory.CreateClient(LlmHttpClientNames.CloudStt);
        try
        {
            if (providers.CreateProvider(provider, client) is not null && client.BaseAddress is not null)
            {
                return client;
            }
        }
        catch
        {
            client.Dispose();
            throw;
        }

        client.Dispose();
        return null;
    }

    private static bool IsUsable(LlmProviderSetting provider) =>
        !string.IsNullOrEmpty(provider.ProtectedApiKey) && LlmProviderReadiness.IsUsable(provider);
}
