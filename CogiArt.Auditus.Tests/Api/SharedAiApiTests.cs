// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.OwnerNotifications;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Auditus.Tests.Integration;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Core;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The choice between the own AI providers and those of the other app, end to end over the real link: the other app is played by the
/// library's own source side of this application, so every read is sealed and opened as between two installations.
/// </summary>
[TestFixture]
[NonParallelizable]
public class SharedAiApiTests
{
    private const string ReturnOrigin = "http://localhost:5090";
    private const string StatusPath = "/api/llm/shared";
    private const string OfferPath = "/api/llm/shared/offer";
    private const string ChoicePath = "/api/llm/shared/choice";
    private const string ProviderId = "shared-test";
    private const string ModelId = "shared-test-model";
    private const string ApiModelId = "shared-test-api-model";
    private const string Address = "https://provider.example.test/v1/";
    private const string Key = "sk-shared-test-marker-7719";

    private readonly FakeModelEndpointClient _endpoints = new();
    private AuditusApiFactory _factory = null!;
    private bool _reachable = true;
    private int _unreached;
    private string _keyRing = string.Empty;
    private HttpClient _client = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _reachable = true;
        _keyRing = Path.Combine(Path.GetTempPath(), $"auditus-shared-ai-tests-{Guid.NewGuid():N}");
        await StartAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        _client.Dispose();
        _factory.Dispose();
        await TestDatabase.RemoveOwnerAsync();
        await TestDatabase.ResetAsync();
        if (Directory.Exists(_keyRing))
        {
            Directory.Delete(_keyRing, recursive: true);
        }
    }

    [Test]
    public async Task Without_a_link_nothing_is_offered_and_the_own_providers_stay()
    {
        var status = await _client.GetStringAsync(StatusPath);

        status.ShouldContain("\"paired\":false");
        status.ShouldContain("\"choice\":null");
        (await (await _client.PostAsync(OfferPath, null)).Content.ReadAsStringAsync()).ShouldContain("NotPaired");
    }

    [Test]
    public async Task Looking_shows_the_offer_without_a_key_and_stores_nothing()
    {
        await ShareProviderAndPairAsync();

        var offer = await (await _client.PostAsync(OfferPath, null)).Content.ReadAsStringAsync();

        offer.ShouldContain(ProviderId);
        offer.ShouldContain(ApiModelId);
        offer.ShouldNotContain(Key);
        (await ChoiceAsync()).ShouldBeNull();
        ShouldNotBeLogged(Key);
    }

    [Test]
    public async Task Taking_a_model_over_stores_the_key_encrypted_and_answers_with_that_model()
    {
        await ShareProviderAndPairAsync();
        await OwnDefaultModelAsync();

        (await UseAsync()).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var choice = (await ChoiceAsync()).ShouldNotBeNull();
        choice.ProtectedApiKey.ShouldNotBeNullOrEmpty();
        choice.ProtectedApiKey.ShouldNotContain(Key);
        (await ResolvedModelAsync()).ShouldBe(ApiModelId);
        var status = await _client.GetStringAsync(StatusPath);
        status.ShouldContain(ModelId);
        status.ShouldNotContain(Key);
        status.ShouldNotContain(choice.ProtectedApiKey);
        ShouldNotBeLogged(Key);
    }

    [TestCase("""{"providerId":"shared-test","address":"https://other.example.test/v1","modelId":"shared-test-model","apiModelId":"shared-test-api-model"}""")]
    [TestCase("""{"providerId":"shared-test","address":"https://provider.example.test/v1/","modelId":"shared-test-model","apiModelId":"another"}""")]
    public async Task Something_else_than_what_was_confirmed_is_not_taken_over(string body)
    {
        await ShareProviderAndPairAsync();

        using var content = new StringContent(body, System.Text.Encoding.UTF8, "application/json");
        var response = await _client.PutAsync(ChoicePath, content);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ChoiceAsync()).ShouldBeNull();
    }

    [Test]
    public async Task A_new_key_at_the_other_app_is_taken_over()
    {
        await ShareProviderAndPairAsync();
        await UseAsync();
        var before = (await ChoiceAsync())!.ProtectedApiKey;
        await SetProviderKeyAsync("sk-shared-test-renewed-4410");

        await CheckAsync();

        var choice = (await ChoiceAsync()).ShouldNotBeNull();
        choice.Pause.ShouldBe(SharedAiPause.None);
        choice.ProtectedApiKey.ShouldNotBe(before);
    }

    [Test]
    public async Task A_new_address_pauses_the_choice_deletes_the_key_and_never_falls_back_to_the_own_model()
    {
        await ShareProviderAndPairAsync();
        await OwnDefaultModelAsync();
        await UseAsync();
        await ExecuteAsync($"UPDATE llm_provider_setting SET base_url = 'https://moved.example.test/v1' WHERE provider_id = '{ProviderId}'");

        await CheckAsync();

        var choice = (await ChoiceAsync()).ShouldNotBeNull();
        (choice.Pause, choice.ProtectedApiKey).ShouldBe((SharedAiPause.Changed, null));
        (await ResolvedModelAsync()).ShouldBeNull();
    }

    [Test]
    public async Task A_link_ended_at_the_other_app_pauses_the_choice_and_reports_it()
    {
        await ShareProviderAndPairAsync();
        await OwnDefaultModelAsync();
        await UseAsync();
        var linkId = (await ChoiceAsync())!.LinkId;
        (await _client.DeleteAsync($"/api/app-link/clients/{linkId}")).IsSuccessStatusCode.ShouldBeTrue();

        await CheckAsync();

        var choice = (await ChoiceAsync()).ShouldNotBeNull();
        choice.Pause.ShouldBe(SharedAiPause.Revoked);
        choice.ProtectedApiKey.ShouldBeNull();
        (await ResolvedModelAsync()).ShouldBeNull();
        await using var scope = _factory.Services.CreateAsyncScope();
        var conditions = await scope.ServiceProvider.GetRequiredService<OwnerNotificationDetector>().DetectAsync(CancellationToken.None);
        conditions.ShouldContain(condition => condition.Kind == OwnerNotificationKind.SharedAiPaused);
    }

    [Test]
    public async Task Going_back_deletes_what_was_taken_over_and_the_own_model_answers_again()
    {
        await ShareProviderAndPairAsync();
        await OwnDefaultModelAsync();
        await UseAsync();

        (await _client.DeleteAsync(ChoicePath)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await ChoiceAsync()).ShouldBeNull();
        (await ResolvedModelAsync()).ShouldBe("own-api-model");
    }

    [Test]
    public async Task The_model_update_leaves_a_taken_over_choice_as_it_is_also_while_it_is_paused()
    {
        await ShareProviderAndPairAsync();
        await UseAsync();
        await ExecuteAsync($"UPDATE llm_provider_setting SET base_url = 'https://moved.example.test/v1' WHERE provider_id = '{ProviderId}'");
        await CheckAsync();
        var before = (await ChoiceAsync()).ShouldNotBeNull();
        before.Pause.ShouldBe(SharedAiPause.Changed);
        _endpoints.Lists[ProviderId] = FakeModelEndpointClient.Listed(ApiModelId);

        (await _client.PostAsync("/api/llm/models/sync", null)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var after = (await ChoiceAsync()).ShouldNotBeNull();
        (after.Pause, after.ModelId, after.ApiModelId, after.BaseUrl, after.ChangedUtc)
            .ShouldBe((before.Pause, before.ModelId, before.ApiModelId, before.BaseUrl, before.ChangedUtc));
        (await ResolvedModelAsync()).ShouldBeNull();
        await using var context = TestDatabase.CreateContext();
        (await context.LlmModelSettings.AsNoTracking().SingleAsync(model => model.IsDefault)).ModelId.ShouldBe(ModelId);
    }

    [TestCase("UPDATE owner_session SET recovery_restricted = true")]
    [TestCase("UPDATE owner_session SET authenticated_utc = created_utc - interval '1 day', created_utc = created_utc - interval '1 day'")]
    public async Task Switching_needs_a_fresh_and_unrestricted_sign_in(string sql)
    {
        await ShareProviderAndPairAsync();
        await ExecuteAsync(sql);

        (await UseAsync()).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await _client.DeleteAsync(ChoicePath)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task The_provider_lock_of_the_it_refuses_taking_over_and_stops_a_choice()
    {
        await ShareProviderAndPairAsync();
        await OwnDefaultModelAsync();
        await UseAsync();
        _client.Dispose();
        _factory.Dispose();
        await StartAsync(new Dictionary<string, string?> { ["Auditus:Administration:ProviderSettingsLocked"] = "true" });

        (await UseAsync()).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ResolvedModelAsync()).ShouldBeNull();
        (await _client.GetStringAsync(StatusPath)).ShouldContain("Locked");
    }

    [Test]
    public async Task A_pass_checks_the_choice_first()
    {
        await ShareProviderAndPairAsync();
        await UseAsync();
        var linkId = (await ChoiceAsync())!.LinkId;
        (await _client.DeleteAsync($"/api/app-link/clients/{linkId}")).IsSuccessStatusCode.ShouldBeTrue();

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IDistillPipeline>().RunOnceAsync(CancellationToken.None);
        }

        (await ChoiceAsync())!.Pause.ShouldBe(SharedAiPause.Revoked);
    }

    [Test]
    public async Task An_app_that_cannot_be_reached_changes_nothing()
    {
        await ShareProviderAndPairAsync();
        await UseAsync();
        _client.Dispose();
        _factory.Dispose();
        _reachable = false;
        await StartAsync();

        await CheckAsync();

        var choice = (await ChoiceAsync()).ShouldNotBeNull();
        choice.Pause.ShouldBe(SharedAiPause.None);
        choice.ProtectedApiKey.ShouldNotBeNullOrEmpty();
        (await ResolvedModelAsync()).ShouldBe(ApiModelId);
    }

    [Test]
    public async Task A_restore_pauses_the_choice_and_deletes_its_key()
    {
        await ShareProviderAndPairAsync();
        await UseAsync();

        await using (var context = TestDatabase.CreateContext())
        {
            await new AfterRestoreCleanup(context).EndAsync(DateTime.UtcNow, CancellationToken.None);
        }

        var choice = (await ChoiceAsync()).ShouldNotBeNull();
        (choice.Pause, choice.ProtectedApiKey).ShouldBe((SharedAiPause.NotPaired, null));
    }

    [Test]
    public async Task A_revocation_known_to_the_sign_in_stops_the_model_without_a_pass()
    {
        await ShareProviderAndPairAsync();
        await OwnDefaultModelAsync();
        await UseAsync();
        var linkId = (await ChoiceAsync())!.LinkId;
        await using (var context = TestDatabase.CreateContext())
        {
            var mark = await context.Set<SignInLinkMark>().FindAsync(SignInLinkMark.SingleId)
                ?? context.Add(new SignInLinkMark { Id = SignInLinkMark.SingleId }).Entity;
            mark.RevokedLinkId = linkId;
            await context.SaveChangesAsync();
        }

        (await ResolvedModelAsync()).ShouldBeNull();
        (await _client.GetStringAsync(StatusPath)).ShouldContain("\"paired\":false");
    }

    [Test]
    public async Task A_check_older_than_five_minutes_is_made_again_before_the_model_is_used()
    {
        await ShareProviderAndPairAsync();
        await UseAsync();
        var linkId = (await ChoiceAsync())!.LinkId;
        (await _client.DeleteAsync($"/api/app-link/clients/{linkId}")).IsSuccessStatusCode.ShouldBeTrue();
        await ConfirmedAgoAsync("6 minutes");

        (await ResolvedModelAsync()).ShouldBeNull();

        (await ChoiceAsync())!.Pause.ShouldBe(SharedAiPause.Revoked);
    }

    [Test]
    public async Task A_check_dated_in_the_future_does_not_count()
    {
        await ShareProviderAndPairAsync();
        await UseAsync();
        await RestartAsync(reachable: false);
        await ExecuteAsync("UPDATE shared_ai_selection SET confirmed_utc = now() + interval '1 hour'");

        (await ResolvedModelAsync()).ShouldBeNull();
        (await _client.GetStringAsync(StatusPath)).ShouldContain("\"pause\":\"Unconfirmed\"");
    }

    [Test]
    public async Task After_a_failed_check_the_other_app_is_not_asked_again_at_once()
    {
        await ShareProviderAndPairAsync();
        await UseAsync();
        await RestartAsync(reachable: false);
        await ConfirmedAgoAsync("6 minutes");
        _unreached = 0;

        (await ResolvedModelAsync()).ShouldBe(ApiModelId);
        (await ResolvedModelAsync()).ShouldBe(ApiModelId);

        _unreached.ShouldBe(1);
    }

    [Test]
    public async Task An_outage_within_48_hours_changes_nothing()
    {
        await ShareProviderAndPairAsync();
        await UseAsync();
        await RestartAsync(reachable: false);
        await ConfirmedAgoAsync("47 hours");

        (await ResolvedModelAsync()).ShouldBe(ApiModelId);
    }

    [Test]
    public async Task A_longer_outage_pauses_the_choice_keeps_it_and_lifts_the_pause_by_itself()
    {
        await ShareProviderAndPairAsync();
        await OwnDefaultModelAsync();
        await UseAsync();
        await RestartAsync(reachable: false);
        await ConfirmedAgoAsync("49 hours");

        (await ResolvedModelAsync()).ShouldBeNull();
        (await _client.GetStringAsync(StatusPath)).ShouldContain("\"pause\":\"Unconfirmed\"");
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var conditions = await scope.ServiceProvider.GetRequiredService<OwnerNotificationDetector>().DetectAsync(CancellationToken.None);
            conditions.ShouldContain(condition => condition.Kind == OwnerNotificationKind.SharedAiPaused);
        }

        await RestartAsync(reachable: true);
        await CheckAsync();

        (await ResolvedModelAsync()).ShouldBe(ApiModelId);
        (await _client.GetStringAsync(StatusPath)).ShouldContain("\"pause\":\"None\"");
    }

    [Test]
    public async Task A_check_that_read_before_the_owner_chose_again_writes_nothing()
    {
        await ShareProviderAndPairAsync();
        await UseAsync();
        var read = (await ChoiceAsync())!;
        (await _client.DeleteAsync(ChoicePath)).IsSuccessStatusCode.ShouldBeTrue();
        await UseAsync();

        await using var scope = _factory.Services.CreateAsyncScope();
        read.Pause = SharedAiPause.Changed;
        (await scope.ServiceProvider.GetRequiredService<ISharedAiSelectionRepository>().TryUpdateAsync(read, CancellationToken.None))
            .ShouldBeFalse();
    }

    [Test]
    public async Task Names_of_the_other_app_are_cleaned_and_a_trailing_slash_is_dropped_before_the_offer()
    {
        await ShareProviderAndPairAsync();
        await ExecuteAsync(
            $"UPDATE llm_provider_setting SET provider_name = E'Shared\\u202E\\nTest', base_url = '{Address.TrimEnd('/')}' WHERE provider_id = '{ProviderId}'");

        var offer = await (await _client.PostAsync(OfferPath, null)).Content.ReadAsStringAsync();

        offer.ShouldContain("\"providerName\":\"Shared Test\"");
        offer.ShouldContain($"\"address\":\"{Address}\"");
        (await UseAsync()).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await ChoiceAsync())!.BaseUrl.ShouldBe(Address);
    }

    [TestCase("?key=1")]
    [TestCase("#part")]
    public async Task An_address_with_a_query_or_fragment_is_not_usable(string tail)
    {
        await ShareProviderAndPairAsync();
        await ExecuteAsync($"UPDATE llm_provider_setting SET base_url = '{Address}{tail}' WHERE provider_id = '{ProviderId}'");

        var offer = await (await _client.PostAsync(OfferPath, null)).Content.ReadAsStringAsync();
        var response = await _client.PutAsJsonAsync(
            ChoicePath, new { providerId = ProviderId, address = Address + tail, modelId = ModelId, apiModelId = ApiModelId });

        offer.ShouldContain("\"usable\":false");
        offer.ShouldContain("\"address\":\"\"");
        offer.ShouldNotContain(tail);
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    private static Task ConfirmedAgoAsync(string interval) =>
        ExecuteAsync($"UPDATE shared_ai_selection SET confirmed_utc = now() - interval '{interval}'");

    private async Task RestartAsync(bool reachable)
    {
        _client.Dispose();
        _factory.Dispose();
        _reachable = reachable;
        await StartAsync();
    }

    private async Task StartAsync(Dictionary<string, string?>? more = null)
    {
        var settings = more ?? [];
        settings[WebHostDefaults.ServerUrlsKey] = "http://127.0.0.1:5080";
        AuditusApiFactory? factory = null;
        factory = new AuditusApiFactory(
            services =>
            {
                PeerAddressStartupFilter.AddFirst(services, IPAddress.Loopback);
                services.RemoveAll<ILlmModelEndpointClient>();
                services.AddSingleton<ILlmModelEndpointClient>(_endpoints);
                services.PostConfigure<CogiArtCommonOptions>(options => options.AppLink.ReturnOrigin = ReturnOrigin);
                foreach (var name in new[] { AppLinkHttpClientNames.Source, AppLinkHttpClientNames.SourceOfThisServer })
                {
                    services.AddHttpClient(name).ConfigurePrimaryHttpMessageHandler(
                        () => _reachable ? factory!.Server.CreateHandler() : new UnreachableHandler(() => Interlocked.Increment(ref _unreached)));
                }
            },
            _keyRing,
            settings: settings);
        _factory = factory;
        _client = await _factory.CreateSignedInClientAsync();
    }

    private async Task ShareProviderAndPairAsync()
    {
        await AddProviderAsync();
        await using var scope = _factory.Services.CreateAsyncScope();
        var (offered, created) = await scope.ServiceProvider.GetRequiredService<AppLinkSourceService>()
            .OfferPairingAsync("auditus", ReturnOrigin, CancellationToken.None);
        offered.ShouldBe(AppLinkPairingOfferOutcome.Created);
        var paired = await scope.ServiceProvider.GetRequiredService<AppLinkPairingService>()
            .PairAsync(created!.Code, CancellationToken.None);
        paired.ShouldBe(AppLinkPairingOutcome.Paired);
    }

    private async Task AddProviderAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var protector = scope.ServiceProvider.GetRequiredService<ISecretProtector>();
        await using var context = TestDatabase.CreateContext();
        context.Add(new LlmProviderSetting
        {
            ProviderId = ProviderId,
            ProviderName = "Shared Test",
            ProtectedApiKey = protector.Protect(Key),
            BaseUrl = Address,
            RequiresApiKey = true,
            IsEnabled = true,
        });
        context.Add(new LlmModelSetting
        {
            ModelId = ModelId,
            ModelName = "Shared Test Model",
            ApiModelId = ApiModelId,
            ProviderId = ProviderId,
            IsEnabled = true,
        });
        await context.SaveChangesAsync();
    }

    private async Task OwnDefaultModelAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var protector = scope.ServiceProvider.GetRequiredService<ISecretProtector>();
        await using var context = TestDatabase.CreateContext();
        context.Add(new LlmProviderSetting
        {
            ProviderId = "own-test",
            ProviderName = "Own Test",
            ProtectedApiKey = protector.Protect("sk-own-test-1"),
            BaseUrl = "https://own.example.test/v1",
            RequiresApiKey = true,
            IsEnabled = true,
        });
        context.Add(new LlmModelSetting
        {
            ModelId = "own-model",
            ModelName = "Own Model",
            ApiModelId = "own-api-model",
            ProviderId = "own-test",
            IsEnabled = true,
            IsDefault = true,
        });
        await context.SaveChangesAsync();
    }

    private async Task SetProviderKeyAsync(string key)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var protectedKey = scope.ServiceProvider.GetRequiredService<ISecretProtector>().Protect(key);
        await using var context = TestDatabase.CreateContext();
        await context.Set<LlmProviderSetting>().Where(row => row.ProviderId == ProviderId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.ProtectedApiKey, protectedKey));
    }

    private Task<HttpResponseMessage> UseAsync() =>
        _client.PutAsJsonAsync(ChoicePath, new { providerId = ProviderId, address = Address, modelId = ModelId, apiModelId = ApiModelId });

    private async Task CheckAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<SharedAiCheck>().RunAsync(CancellationToken.None);
    }

    private async Task<string?> ResolvedModelAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var configured = await scope.ServiceProvider.GetRequiredService<ILlmProviderFactory>()
            .ResolveDefaultAsync(CancellationToken.None);
        return configured?.ApiModelId;
    }

    private static async Task<SharedAiSelection?> ChoiceAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.Set<SharedAiSelection>().AsNoTracking().SingleOrDefaultAsync();
    }

    private void ShouldNotBeLogged(string secret) =>
        _factory.Logs.AllText.ShouldNotContain(line => line.Contains(secret, StringComparison.Ordinal));

    private static async Task ExecuteAsync(string sql)
    {
        await using var context = TestDatabase.CreateContext();
        (await context.Database.ExecuteSqlRawAsync(sql)).ShouldBeGreaterThan(0);
    }

    private sealed class UnreachableHandler(Func<int> asked) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            asked();
            return Task.FromException<HttpResponseMessage>(new HttpRequestException());
        }
    }
}
