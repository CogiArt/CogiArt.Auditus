// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models.Assistant;
using CogiArt.Auditus.Api.Presentation.Constants;
using CogiArt.Auditus.Api.Presentation.Hosting;
using CogiArt.Auditus.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Auditus.Api.Presentation.Security;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// A page that shows several apps (<c>Auditus:Hosting:FrameOrigins</c>) works on notes; what gives access or changes mailboxes,
/// channels, keys or devices is done on Auditus' own page: the answer names it. A program's route takes nothing from that page.
/// </summary>
[TestFixture]
[NonParallelizable]
public class SharedPageApiTests
{
    private const string FrameOrigin = "https://apps.example.org";
    private const string ForeignOrigin = "https://other.example.org";
    private const string PublicOrigin = "https://auditus.example.org";
    private const string LogoutPath = "/api/session/logout";
    private const string LoginPath = "/api/session/login";
    private const string SpeechPath = "/api/speech/settings";
    private const string ProxyNetwork = "172.30.0.0/24";

    private static readonly Dictionary<string, string?> Framed = new()
    {
        [AuditusHostingProfile.FrameOriginsKey + ":0"] = FrameOrigin,
    };

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.EndSessionsAsync();
        await TestDatabase.RemoveOwnerAsync();
    }

    [TearDown]
    public async Task TearDown() => await TestDatabase.RemoveOwnerAsync();

    [Test]
    public async Task The_frame_learns_without_a_sign_in_that_the_write_rules_apply()
    {
        using var factory = new AuditusApiFactory(settings: Framed);
        using var client = factory.CreateClient();

        var response = await client.GetAsync(KcFrameSignal.Path);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("writeRules").GetInt32()
            .ShouldBe(KcFrameSignal.WriteRules);
    }

    [Test]
    public async Task Without_frame_origins_there_is_no_such_answer()
    {
        using var factory = new AuditusApiFactory();
        using var client = factory.CreateClient();

        (await client.GetAsync(KcFrameSignal.Path)).StatusCode.ShouldNotBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task The_shared_page_works_on_notes_and_names_the_own_page_for_the_rest()
    {
        using var factory = new AuditusApiFactory(settings: Framed);
        using var client = factory.CreateGuardedClient();
        var ownOrigin = client.BaseAddress!.GetLeftPart(UriPartial.Authority);
        From(client, ownOrigin);
        await AuditusApiFactory.SignInAsync(client);
        From(client, FrameOrigin);

        (await client.PutAsync($"/api/notes/{Guid.NewGuid()}/done", null)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        ShouldNameTheOwnPage(await client.PostAsJsonAsync("/api/source-accounts", new { }));
        ShouldNameTheOwnPage(await client.PutAsJsonAsync("/api/mcp-access", new { }));
        ShouldNameTheOwnPage(await client.PostAsync($"/api/linked-device-links/{Guid.NewGuid()}", null));
        ShouldNameTheOwnPage(await client.DeleteAsync($"/api/llm/providers/{Guid.NewGuid()}"));
        ShouldNameTheOwnPage(await client.PostAsync("/api/vault/pairing-code", null));

        From(client, ownOrigin);
        (await client.PostAsync($"/api/linked-device-links/{Guid.NewGuid()}", null)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task A_card_that_changes_a_setting_is_confirmed_and_undone_on_the_own_page_only()
    {
        using var factory = new AuditusApiFactory(settings: Framed);
        using var client = factory.CreateGuardedClient();
        var ownOrigin = client.BaseAddress!.GetLeftPart(UriPartial.Authority);
        From(client, ownOrigin);
        await AuditusApiFactory.SignInAsync(client);
        var store = factory.Services.GetRequiredService<IPendingAssistantActionStore>();
        var pending = new PendingAssistantAction(
            Guid.NewGuid(), AssistantActionKind.DailyTokenLimit, [], "1000", "40000", DateTime.UtcNow.AddMinutes(5));
        store.Open(pending);
        From(client, FrameOrigin);

        ShouldNameTheOwnPage(await client.PostAsync($"/api/assistant/actions/{pending.Id}/confirm", null));
        store.Current()!.Id.ShouldBe(pending.Id);
        var waiting = JsonDocument.Parse(await client.GetStringAsync("/api/assistant/actions/waiting")).RootElement;
        waiting.EnumerateObject().Select(property => property.Name).ShouldBe(["kind", "expiresUtc"]);
        waiting.GetProperty("kind").GetString().ShouldBe(nameof(AssistantActionKind.DailyTokenLimit));

        From(client, ownOrigin);
        var confirmed = await client.PostAsync($"/api/assistant/actions/{pending.Id}/confirm", null);
        confirmed.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.GetAsync("/api/assistant/actions/waiting")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var logId = JsonDocument.Parse(await confirmed.Content.ReadAsStringAsync()).RootElement.GetProperty("logId").GetGuid();

        From(client, FrameOrigin);
        ShouldNameTheOwnPage(await client.PostAsync($"/api/assistant/actions/log/{logId}/undo", null));
        From(client, ownOrigin);
        (await client.PostAsync($"/api/assistant/actions/log/{logId}/undo", null)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task A_device_route_takes_nothing_from_the_shared_page()
    {
        using var factory = new AuditusApiFactory(settings: Framed);
        using var client = factory.CreateGuardedClient();
        From(client, FrameOrigin);

        (await client.PostAsJsonAsync("/api/vault/device/pair", new { })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task In_the_internet_mode_the_shared_page_passes_the_request_guard_and_another_page_does_not()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"auditus-shared-page-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        var settings = InternetModeApiTests.InternetSettings(Path.Combine(folder, "setup-code"), ProxyNetwork);
        settings[AuditusHostingProfile.FrameOriginsKey + ":0"] = FrameOrigin;
        using var factory = new AuditusApiFactory(settings: settings);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri(PublicOrigin),
        });
        client.DefaultRequestHeaders.Add(RequestGuardHeaders.RequiredHeaderName, RequestGuardHeaders.RequiredHeaderValue);

        From(client, FrameOrigin);
        (await client.PostAsync(LogoutPath, null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        ShouldNameTheOwnPage(await client.PostAsJsonAsync(LoginPath, new { password = "wrong" }));

        From(client, ForeignOrigin);
        var foreign = await client.PostAsync(LogoutPath, null);
        foreign.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        foreign.Headers.Contains(KcFreshSignIn.HeaderName).ShouldBeFalse();
    }

    [Test]
    public async Task A_speech_change_from_the_frame_that_needs_a_confirmation_names_the_own_page()
    {
        using var factory = new AuditusApiFactory(settings: Framed);
        using var client = factory.CreateGuardedClient();
        From(client, client.BaseAddress!.GetLeftPart(UriPartial.Authority));
        await AuditusApiFactory.SignInAsync(client);
        (await client.PutAsJsonAsync(SpeechPath, new { engine = nameof(SpeechEngine.LocalStt), aiCorrection = false }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await using (var context = TestDatabase.CreateContext())
        {
            await context.Database.ExecuteSqlRawAsync(
                "UPDATE owner_session SET authenticated_utc = created_utc - interval '1 day', created_utc = created_utc - interval '1 day'");
        }

        From(client, FrameOrigin);
        var response = await client.PutAsJsonAsync(SpeechPath, new { engine = nameof(SpeechEngine.LocalStt), aiCorrection = true });

        ShouldNameTheOwnPage(response);
        response.Headers.Contains(FreshSignInRequirement.ResponseHeaderName).ShouldBeFalse();
    }

    [TestCase("POST", "/api/source-accounts", "{}")]
    [TestCase("PUT", "/api/source-accounts/00000000-0000-0000-0000-000000000001/password", """{"password":"x"}""")]
    [TestCase("PUT", "/api/source-accounts/00000000-0000-0000-0000-000000000001/processing-mode", """{"mode":"NotifyOnly"}""")]
    [TestCase("PUT", "/api/llm/models/any/enabled", """{"isEnabled":true}""")]
    public async Task An_older_sign_in_on_the_shared_page_is_sent_to_the_own_page(string method, string path, string body)
    {
        using var factory = new AuditusApiFactory(settings: Framed);
        using var client = factory.CreateGuardedClient();
        From(client, client.BaseAddress!.GetLeftPart(UriPartial.Authority));
        await AuditusApiFactory.SignInAsync(client);
        await using (var context = TestDatabase.CreateContext())
        {
            await context.Database.ExecuteSqlRawAsync(
                "UPDATE owner_session SET authenticated_utc = created_utc - interval '1 day', created_utc = created_utc - interval '1 day'");
        }

        From(client, FrameOrigin);
        using var request = new HttpRequestMessage(new HttpMethod(method), path)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };

        ShouldNameTheOwnPage(await client.SendAsync(request));
    }

    private static void ShouldNameTheOwnPage(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        response.Headers.GetValues(KcFreshSignIn.HeaderName).ShouldBe([KcFreshSignIn.OwnPageValue]);
    }

    private static void From(HttpClient client, string origin)
    {
        client.DefaultRequestHeaders.Remove(HeaderNames.Origin);
        client.DefaultRequestHeaders.Add(HeaderNames.Origin, origin);
    }
}
