// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Models;
using NSubstitute;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The cloud recognition of a handler test: the stored providers are the ones the test names, none by default.
/// </summary>
internal static class TestCloudSpeech
{
    internal static CloudSpeechProviders With(params LlmProviderSetting[] stored)
    {
        var settings = Substitute.For<ILlmSettingsRepository>();
        settings.ListProvidersAsync(default).ReturnsForAnyArgs([.. stored]);
        settings.ReadProviderAsync(default!, default)
            .ReturnsForAnyArgs(call => stored.FirstOrDefault(provider => provider.ProviderId == call.ArgAt<string>(0)));
        return new CloudSpeechProviders(settings);
    }

    internal static LlmProviderSetting Provider(string providerId, bool hasKey = true, bool isEnabled = true) => new()
    {
        ProviderId = providerId, ProviderName = providerId, BaseUrl = "https://llm.test/v1/", RequiresApiKey = true,
        ProtectedApiKey = hasKey ? "protected" : null, IsEnabled = isEnabled,
    };
}
