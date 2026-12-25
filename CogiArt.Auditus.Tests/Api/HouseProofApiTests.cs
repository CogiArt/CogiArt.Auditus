// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Presentation.Security;
using CogiArt.Auditus.Tests.Integration;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.Speech.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The steps that send something new out of the installation, in a session that came from a sign-in at another app: they need a fresh
/// proof there and an answer of that app. Refusing, withdrawing and switching off stay free, and an own session is never asked about.
/// The other app of these tests cannot be reached.
/// </summary>
[TestFixture]
[NonParallelizable]
public class HouseProofApiTests
{
    private const string ProvidersPath = "/api/llm/providers";
    private const string SpeechPath = "/api/speech/settings";
    private const string ConsentPath = "/api/speech/settings/cloud-consent";
    private const string SignedInPath = "/api/session/pending-changes";
    private const string ProviderId = "house-proof";
    private const string AgeSql =
        "UPDATE owner_session SET authenticated_utc = created_utc - interval '1 day', created_utc = created_utc - interval '1 day'";

    private AuditusApiFactory _factory = null!;
    private HttpClient _client = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.EndSessionsAsync();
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
        await TestDatabase.ResetAsync();
    }

    [Test]
    public async Task Switching_an_AI_provider_on_is_refused_while_the_other_app_does_not_answer()
    {
        await MakeDerivedAsync();

        ShouldSay(await _client.PostAsJsonAsync(ProvidersPath, Provider(enabled: true)), FreshSignInRequirement.HouseUnreachableHeaderValue);

        (await _client.GetStringAsync(ProvidersPath)).ShouldNotContain(ProviderId);
        (await _client.GetAsync(SignedInPath)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task An_AI_provider_that_stays_off_and_its_removal_need_no_answer_of_the_other_app()
    {
        await MakeDerivedAsync();

        (await _client.PostAsJsonAsync(ProvidersPath, Provider(enabled: false))).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _client.DeleteAsync($"{ProvidersPath}/{ProviderId}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task A_cloud_speech_model_is_refused_while_the_other_app_does_not_answer()
    {
        await MakeDerivedAsync();

        ShouldSay(
            await _client.PutAsJsonAsync(SpeechPath, new { engine = nameof(SpeechEngine.LocalStt), recognitionModel = SpeechModelIds.CloudGroq }),
            FreshSignInRequirement.HouseUnreachableHeaderValue);
    }

    [Test]
    public async Task A_stale_session_is_told_to_prove_itself_before_the_other_app_is_asked()
    {
        await MakeDerivedAsync();
        await ExecuteAsync(AgeSql);

        ShouldSay(
            await _client.PutAsJsonAsync(SpeechPath, new { engine = nameof(SpeechEngine.LocalStt), recognitionModel = SpeechModelIds.CloudGroq }),
            FreshSignInRequirement.ResponseHeaderValue);
    }

    [Test]
    public async Task Agreeing_to_a_cloud_service_is_refused_while_the_other_app_does_not_answer()
    {
        await MakeDerivedAsync();

        ShouldSay(
            await _client.PostAsJsonAsync(ConsentPath, new { kind = "recognition", host = "api.example.org" }),
            FreshSignInRequirement.HouseUnreachableHeaderValue);
    }

    [Test]
    public async Task Switching_speech_off_is_free()
    {
        await MakeDerivedAsync();
        await ExecuteAsync(AgeSql);

        (await _client.PutAsJsonAsync(SpeechPath, new { engine = nameof(SpeechEngine.None) })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task A_restricted_session_of_the_other_app_takes_no_such_step()
    {
        await MakeDerivedAsync();
        await ExecuteAsync("UPDATE owner_session SET recovery_restricted = true");

        var response = await _client.PostAsJsonAsync(ConsentPath, new { kind = "recognition", host = "api.example.org" });

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        response.Headers.GetValues(UnrestrictedSessionRequirement.ResponseHeaderName).Single()
            .ShouldBe(UnrestrictedSessionRequirement.ResponseHeaderValue);
    }

    [Test]
    public async Task An_own_session_is_never_asked_about_and_stays_signed_in()
    {
        var response = await _client.PutAsJsonAsync(
            SpeechPath, new { engine = nameof(SpeechEngine.LocalStt), recognitionModel = SpeechModelIds.CloudGroq });

        response.StatusCode.ShouldNotBe(HttpStatusCode.Unauthorized);
        response.Headers.Contains(FreshSignInRequirement.ResponseHeaderName).ShouldBeFalse();
        (await _client.GetAsync(SignedInPath)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static object Provider(bool enabled) => new
    {
        providerId = ProviderId, providerName = "House proof", requiresApiKey = false,
        baseUrl = "https://api.groq.com/openai/v1", apiVersion = "v1", isEnabled = enabled, priority = 1,
    };

    private static void ShouldSay(HttpResponseMessage response, string value)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        response.Headers.GetValues(FreshSignInRequirement.ResponseHeaderName).Single().ShouldBe(value);
    }

    private async Task MakeDerivedAsync()
    {
        Guid sessionId;
        await using (var context = TestDatabase.CreateContext())
        {
            await context.OwnerSessions.ExecuteUpdateAsync(setters => setters.SetProperty(session => session.AuthMethod, OwnerAuthMethod.House));
            sessionId = await context.OwnerSessions.Select(session => session.Id).SingleAsync();
        }

        await HouseSignInRows.SeedAsync(sessionId, DateTime.UtcNow, _factory.Services.GetRequiredService<AppLinkSecretProtector>());
    }

    private static async Task ExecuteAsync(string sql)
    {
        await using var context = TestDatabase.CreateContext();
        (await context.Database.ExecuteSqlRawAsync(sql)).ShouldBeGreaterThan(0);
    }
}
