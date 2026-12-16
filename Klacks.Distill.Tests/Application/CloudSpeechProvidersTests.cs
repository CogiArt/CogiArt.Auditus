// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// A cloud model can be used only when its own provider is stored, switched on and has its key.
/// </summary>
[TestFixture]
public class CloudSpeechProvidersTests
{
    [Test]
    public async Task Only_models_whose_provider_is_on_and_has_its_key_are_usable()
    {
        var providers = TestCloudSpeech.With(
            TestCloudSpeech.Provider("groq"),
            TestCloudSpeech.Provider(LlmProviderIds.OpenAi, hasKey: false),
            TestCloudSpeech.Provider(LlmProviderIds.Mistral, isEnabled: false),
            TestCloudSpeech.Provider(LlmProviderIds.Anthropic));

        (await providers.ListUsableAsync(CancellationToken.None)).ShouldBe([SpeechModelIds.CloudGroq]);
        (await providers.FindUsableAsync(CloudSpeechModels.Find(SpeechModelIds.CloudGroq)!, CancellationToken.None))!.ProviderId.ShouldBe("groq");
        (await providers.FindUsableAsync(CloudSpeechModels.Find(SpeechModelIds.CloudOpenAi)!, CancellationToken.None)).ShouldBeNull();
        (await providers.FindUsableAsync(CloudSpeechModels.Find(SpeechModelIds.CloudMistral)!, CancellationToken.None)).ShouldBeNull();
    }

    [Test]
    public async Task A_provider_stored_as_needing_no_key_is_still_not_usable_without_one()
    {
        var provider = TestCloudSpeech.Provider("groq", hasKey: false);
        provider.RequiresApiKey = false;

        (await TestCloudSpeech.With(provider).ListUsableAsync(CancellationToken.None)).ShouldBeEmpty();
    }

    [Test]
    public void Every_cloud_choice_has_its_model_and_no_local_model_counts_as_cloud()
    {
        CloudSpeechModels.All.Select(model => model.Id).ShouldBe(SpeechModelIds.CloudChoices);
        SpeechModelIds.IsCloud(SpeechModelIds.Recognition).ShouldBeFalse();
        SpeechModelIds.IsCloud(SpeechModelIds.Ribbon).ShouldBeFalse();
        CloudSpeechModels.All.Select(model => model.ProviderId).ShouldBeSubsetOf(KnownLlmProviderCatalog.Entries.Select(entry => entry.ProviderId));
    }
}
