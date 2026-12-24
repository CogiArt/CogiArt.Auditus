// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Llm;
using CogiArt.Auditus.Api.Infrastructure.Security;
using CogiArt.Auditus.Tests.LinkedDevices;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace CogiArt.Auditus.Tests.Infrastructure;

/// <summary>
/// What Auditus hands to the library's AppLink source: every stored provider, also a switched-off one and one without a key, with its
/// key in plain text and its models (matched without regard to letter case); a key that cannot be decrypted fails the whole read, so a
/// linked app keeps its copy instead of losing the key.
/// </summary>
[TestFixture]
public class AuditusSharedAiProviderReaderTests
{
    private const string Key = "shared-key-4711";

    private readonly DataProtectionSecretProtector _protector = new(new EphemeralDataProtectionProvider());

    [Test]
    public async Task Every_provider_travels_with_its_key_and_models_also_a_switched_off_one()
    {
        var repository = Repository(
            [Provider("openai", Key, isEnabled: true), Provider("Mistral", null, isEnabled: false)],
            [Model("m-1", "openai", isDefault: true), Model("m-2", "mistral", isEnabled: false)]);

        var set = await Reader(repository).ReadAsync(CancellationToken.None);

        set.DefaultModelId.ShouldBe("m-1");
        set.Providers.Select(provider => (provider.ProviderId, provider.ApiKey, provider.IsEnabled))
            .ShouldBe([("openai", Key, true), ("Mistral", null, false)]);
        var openai = set.Providers[0];
        (openai.ProviderName, openai.BaseUrl, openai.ApiVersion, openai.RequiresApiKey, openai.Priority)
            .ShouldBe(("openai name", "https://openai.test/v1/", "2026-01", true, 3));
        openai.Models.Select(model => (model.ModelId, model.ApiModelId, model.ModelName, model.IsEnabled))
            .ShouldBe([("m-1", "api-m-1", "name m-1", true)]);
        set.Providers[1].Models.Select(model => (model.ModelId, model.IsEnabled)).ShouldBe([("m-2", false)]);
    }

    [Test]
    public async Task Without_a_default_model_none_is_named()
    {
        var set = await Reader(Repository([], [])).ReadAsync(CancellationToken.None);

        set.DefaultModelId.ShouldBeNull();
        set.Providers.ShouldBeEmpty();
    }

    [Test]
    public async Task A_key_that_cannot_be_decrypted_fails_the_read_instead_of_leaving_it_out()
    {
        var protector = new SwitchableSecretProtector(_protector);
        var repository = Repository([Provider("openai", Key, isEnabled: true)], []);
        protector.UnprotectFails = true;

        var reader = new AuditusSharedAiProviderReader(repository, protector, Options.Create(new AdministrationOptions()), Reachable(), Owners(null));

        await Should.ThrowAsync<CryptographicException>(() => reader.ReadAsync(CancellationToken.None));
    }

    [TestCase(false, true)]
    [TestCase(true, false)]
    public async Task A_broken_key_of_a_provider_that_sends_none_does_not_fail_the_read(bool isEnabled, bool requiresApiKey)
    {
        var protector = new SwitchableSecretProtector(_protector);
        var provider = Provider("openai", Key, isEnabled);
        provider.RequiresApiKey = requiresApiKey;
        var repository = Repository([provider], []);
        protector.UnprotectFails = true;
        var reader = new AuditusSharedAiProviderReader(repository, protector, Options.Create(new AdministrationOptions()), Reachable(), Owners(null));

        var set = await reader.ReadAsync(CancellationToken.None);

        set.Providers.Single().ApiKey.ShouldBeNull();
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task The_lock_of_the_it_is_reported(bool locked)
    {
        var reader = new AuditusSharedAiProviderReader(
            Repository([], []), _protector, Options.Create(new AdministrationOptions { ProviderSettingsLocked = locked }), Reachable(),
            Owners(null));

        (await reader.IsLockedAsync(CancellationToken.None)).ShouldBe(locked);
    }

    [Test]
    public async Task Without_an_address_a_linked_app_could_reach_it_counts_as_locked()
    {
        var reader = new AuditusSharedAiProviderReader(
            Repository([], []), _protector, Options.Create(new AdministrationOptions()),
            Options.Create(new DeploymentOptions { ListeningUrls = "http://unix:/run/auditus/api.sock" }), Owners(null));

        (await reader.IsLockedAsync(CancellationToken.None)).ShouldBeTrue();
    }

    [TestCase(null, false)]
    [TestCase("closed", true)]
    [TestCase("a value of a later version", true)]
    public async Task A_closed_own_door_counts_as_locked(string? mark, bool locked)
    {
        var reader = new AuditusSharedAiProviderReader(
            Repository([], []), _protector, Options.Create(new AdministrationOptions()), Reachable(),
            Owners(new OwnerAccount { OwnDoorMark = mark }));

        (await reader.IsLockedAsync(CancellationToken.None)).ShouldBe(locked);
    }

    private static IOwnerAccountRepository Owners(OwnerAccount? owner)
    {
        var owners = Substitute.For<IOwnerAccountRepository>();
        owners.FindAsync(Arg.Any<CancellationToken>()).Returns(owner);
        return owners;
    }

    private static IOptions<DeploymentOptions> Reachable() =>
        Options.Create(new DeploymentOptions { ListeningUrls = "http://127.0.0.1:5080" });

    private AuditusSharedAiProviderReader Reader(ILlmSettingsRepository repository) =>
        new(repository, _protector, Options.Create(new AdministrationOptions()), Reachable(), Owners(null));

    private static ILlmSettingsRepository Repository(List<LlmProviderSetting> providers, List<LlmModelSetting> models)
    {
        var repository = Substitute.For<ILlmSettingsRepository>();
        repository.ListProvidersAsync(Arg.Any<CancellationToken>()).Returns(providers);
        repository.ListModelsAsync(Arg.Any<CancellationToken>()).Returns(models);
        return repository;
    }

    private LlmProviderSetting Provider(string id, string? key, bool isEnabled) => new()
    {
        Id = Guid.NewGuid(),
        ProviderId = id,
        ProviderName = $"{id} name",
        ProtectedApiKey = key is null ? null : _protector.Protect(key),
        BaseUrl = $"https://{id}.test/v1/",
        ApiVersion = "2026-01",
        RequiresApiKey = true,
        IsEnabled = isEnabled,
        Priority = 3,
    };

    private static LlmModelSetting Model(string id, string providerId, bool isEnabled = true, bool isDefault = false) => new()
    {
        Id = Guid.NewGuid(),
        ModelId = id,
        ApiModelId = $"api-{id}",
        ModelName = $"name {id}",
        ProviderId = providerId,
        IsEnabled = isEnabled,
        IsDefault = isDefault,
    };
}
