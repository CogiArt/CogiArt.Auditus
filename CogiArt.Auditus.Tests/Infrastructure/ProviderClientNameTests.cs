// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Models.Assistant;
using CogiArt.Auditus.Api.Domain.Services.Assistant.Providers;
using CogiArt.Auditus.Api.Infrastructure.Services.Assistant.Providers.Generic;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace CogiArt.Auditus.Tests.Infrastructure;

/// <summary>The generic provider gives no endpoint a special client name.</summary>
[TestFixture]
public class ProviderClientNameTests
{
    private const string BaseUrl = "https://api.kimi.com/coding/v1/";
    private const string SpecialClientName = "claude-code";
    private const string Answer = """{"choices":[{"message":{"content":"ok"},"finish_reason":"stop"}]}""";

    [Test]
    public async Task A_request_to_Kimi_carries_no_special_client_name()
    {
        using var handler = new StubHttpMessageHandler(Answer);
        using var httpClient = new HttpClient(handler);
        var provider = new GenericOpenAICompatibleProvider(
            httpClient, NullLogger<GenericOpenAICompatibleProvider>.Instance, new ConfigurationBuilder().Build());
        provider.Configure(new LLMProvider
        {
            ProviderId = "kimi", ProviderName = "Kimi", ApiKey = "test-key", BaseUrl = BaseUrl, IsEnabled = true, RequiresApiKey = true,
        });

        await provider.ProcessAsync(new LLMProviderRequest { ModelId = "kimi-for-coding", Message = "Hello" });

        handler.Requests.ShouldHaveSingleItem().Headers.UserAgent.ToString().ShouldNotContain(SpecialClientName);
    }
}
