// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Http.Headers;
using CogiArt.Common.Api.Llm.Clients;
using CogiArt.Common.Api.Speech.Cloud;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Llm;
using CogiArt.Auditus.Api.Infrastructure.Security;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;

namespace CogiArt.Auditus.Tests.Infrastructure;

/// <summary>
/// Auditus' cloud recognition providers for the speech area of the CogiArt.Common library: a provider counts only when it is stored,
/// switched on and has its key (also when stored as needing none) and passes Auditus' endpoint rule; the client is Auditus' guarded
/// <c>cloud-stt</c> client, set to the stored address and key; a key that no longer decrypts gives no client.
/// </summary>
[TestFixture]
public class AuditusCloudSpeechProviderSourceTests
{
    private const string ApiKey = "stored-key";
    private const string BaseUrl = "https://llm.test/v1/";

    private readonly DataProtectionSecretProtector _protector = new(new EphemeralDataProtectionProvider());
    private ServiceProvider _services = null!;
    private IHttpClientFactory _clients = null!;

    [SetUp]
    public void SetUp()
    {
        _services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IConfiguration>(new ConfigurationBuilder().Build())
            .BuildServiceProvider();
        _clients = Substitute.For<IHttpClientFactory>();
        _clients.CreateClient(LlmHttpClientNames.CloudStt).Returns(_ => new HttpClient());
    }

    [TearDown]
    public async Task TearDown() => await _services.DisposeAsync();

    [Test]
    public async Task Only_providers_that_are_on_and_have_their_key_are_usable()
    {
        var source = With(
            Provider("groq"),
            Provider(LlmProviderIds.OpenAi, hasKey: false),
            Provider(LlmProviderIds.Mistral, isEnabled: false));

        (await source.ListUsableProviderIdsAsync(CancellationToken.None)).ShouldBe(["groq"]);
        using (var client = await source.CreateClientAsync("groq", CancellationToken.None))
        {
            client.ShouldNotBeNull();
        }

        (await source.CreateClientAsync(LlmProviderIds.OpenAi, CancellationToken.None)).ShouldBeNull();
        (await source.CreateClientAsync(LlmProviderIds.Mistral, CancellationToken.None)).ShouldBeNull();
        (await source.CreateClientAsync("unknown", CancellationToken.None)).ShouldBeNull();
    }

    [Test]
    public async Task A_provider_stored_as_needing_no_key_is_still_not_usable_without_one()
    {
        var provider = Provider("groq", hasKey: false);
        provider.RequiresApiKey = false;

        (await With(provider).ListUsableProviderIdsAsync(CancellationToken.None)).ShouldBeEmpty();
    }

    [TestCaseSource(nameof(CloudProviderIds))]
    public async Task The_client_is_the_guarded_cloud_stt_client_set_to_the_stored_address_and_key(string providerId)
    {
        using var client = await With(Provider(providerId)).CreateClientAsync(providerId, CancellationToken.None);

        _clients.Received(1).CreateClient(LlmHttpClientNames.CloudStt);
        client!.BaseAddress.ShouldBe(new Uri(BaseUrl));
        client.DefaultRequestHeaders.Authorization.ShouldBe(new AuthenticationHeaderValue("Bearer", ApiKey));
    }

    [Test]
    public async Task A_key_that_no_longer_decrypts_gives_no_client()
    {
        var provider = Provider("groq");
        provider.ProtectedApiKey = "not-a-protected-value";

        (await With(provider).CreateClientAsync("groq", CancellationToken.None)).ShouldBeNull();
    }

    [Test]
    public void Every_cloud_choice_has_a_known_provider_and_no_local_model_counts_as_cloud()
    {
        CloudSpeechModels.All.Select(model => model.Id).ShouldBe(SpeechModelIds.CloudChoices);
        SpeechModelIds.IsCloud(SpeechModelIds.Recognition).ShouldBeFalse();
        SpeechModelIds.IsCloud(SpeechModelIds.Ribbon).ShouldBeFalse();
        CloudSpeechModels.All.Select(model => model.ProviderId).ShouldBeSubsetOf(KnownLlmProviderCatalog.Entries.Select(entry => entry.ProviderId));
    }

    private static IEnumerable<string> CloudProviderIds() => CloudSpeechModels.All.Select(model => model.ProviderId).Distinct();

    private AuditusCloudSpeechProviderSource With(params LlmProviderSetting[] stored)
    {
        var settings = Substitute.For<ILlmSettingsRepository>();
        settings.ListProvidersAsync(default).ReturnsForAnyArgs([.. stored]);
        settings.ReadProviderAsync(default!, default)
            .ReturnsForAnyArgs(call => stored.FirstOrDefault(provider => provider.ProviderId == call.ArgAt<string>(0)));
        var factory = new LlmProviderFactory(_services, Substitute.For<IHttpClientFactory>(), settings, _protector, NullLogger<LlmProviderFactory>.Instance);
        return new AuditusCloudSpeechProviderSource(settings, _clients, factory);
    }

    private LlmProviderSetting Provider(string providerId, bool hasKey = true, bool isEnabled = true) => new()
    {
        Id = Guid.NewGuid(), ProviderId = providerId, ProviderName = providerId, BaseUrl = BaseUrl, RequiresApiKey = true,
        ProtectedApiKey = hasKey ? _protector.Protect(ApiKey) : null, IsEnabled = isEnabled, Priority = 1,
    };
}
