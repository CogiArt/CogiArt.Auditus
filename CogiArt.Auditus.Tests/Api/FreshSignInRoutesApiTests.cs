// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using CogiArt.Auditus.Api.Presentation.Security;
using CogiArt.Auditus.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The routes that need a fresh sign-in, through the real pipeline: deleting a source account or an AI provider and choosing the
/// default model. An older sign-in is answered with the mark of the step-up and nothing changes.
/// </summary>
[TestFixture]
public class FreshSignInRoutesApiTests
{
    private const string ProvidersPath = "/api/llm/providers";
    private const string ModelsPath = "/api/llm/models";
    private const string AccountsPath = "/api/source-accounts";
    private const string ProviderId = "session-rules";
    private const string ModelId = "session-rules-model";
    private const string AgeSql =
        "UPDATE owner_session SET authenticated_utc = created_utc - interval '1 day', created_utc = created_utc - interval '1 day'";

    private AuditusApiFactory _factory = null!;
    private HttpClient _client = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _factory = new AuditusApiFactory();
        _client = await _factory.CreateSignedInClientAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        _client.Dispose();
        _factory.Dispose();
        await TestDatabase.RemoveOwnerAsync();
    }

    [Test]
    public async Task An_old_sign_in_may_not_delete_a_source_account()
    {
        var created = await _client.PostAsJsonAsync(AccountsPath, new
        {
            displayName = "Private", host = "imap.example.org", port = 993, useSsl = true, userName = "a@example.org", password = "pw",
        });
        created.StatusCode.ShouldBe(HttpStatusCode.OK);
        var id = await created.Content.ReadFromJsonAsync<Guid>();
        await ExecuteAsync(AgeSql);

        ShouldAskForAFreshSignIn(await _client.DeleteAsync($"{AccountsPath}/{id}"));

        (await _client.GetStringAsync(AccountsPath)).ShouldContain(id.ToString());
    }

    [Test]
    public async Task An_old_sign_in_may_not_delete_a_provider()
    {
        await AddProviderAsync();
        await ExecuteAsync(AgeSql);

        ShouldAskForAFreshSignIn(await _client.DeleteAsync($"{ProvidersPath}/{ProviderId}"));

        (await _client.GetStringAsync(ProvidersPath)).ShouldContain(ProviderId);
    }

    [Test]
    public async Task An_old_sign_in_may_not_choose_the_default_model()
    {
        await AddProviderAsync();
        (await _client.PostAsJsonAsync(ModelsPath, new { modelId = ModelId, modelName = "Model", apiModelId = "model", providerId = ProviderId }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await ExecuteAsync(AgeSql);

        ShouldAskForAFreshSignIn(await _client.PutAsync($"{ModelsPath}/{ModelId}/default", null));

        await using var context = TestDatabase.CreateContext();
        (await context.LlmModelSettings.AsNoTracking().AnyAsync(model => model.ModelId == ModelId && model.IsDefault)).ShouldBeFalse();
    }

    private async Task AddProviderAsync() =>
        (await _client.PostAsJsonAsync(ProvidersPath, new
        {
            providerId = ProviderId, providerName = "Session rules", apiKey = "sk-session-rules-key-7741", requiresApiKey = true,
            baseUrl = "https://api.groq.com/openai/v1", apiVersion = "v1", isEnabled = true, priority = 1,
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

    private static void ShouldAskForAFreshSignIn(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        response.Headers.GetValues(FreshSignInRequirement.ResponseHeaderName).Single().ShouldBe(FreshSignInRequirement.ResponseHeaderValue);
    }

    private static async Task ExecuteAsync(string sql)
    {
        await using var context = TestDatabase.CreateContext();
        (await context.Database.ExecuteSqlRawAsync(sql)).ShouldBeGreaterThan(0);
    }
}
