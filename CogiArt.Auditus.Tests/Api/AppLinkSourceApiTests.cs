// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.AppLink.Wire;
using CogiArt.Common.Api.Speech.Shared;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Auditus.Api.Presentation.Security;
using CogiArt.Auditus.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// Auditus as the source of the library's AppLink, through the real pipeline: the owner creates a link code with a fresh, unrestricted
/// sign-in only; the library's own linked-side client (no cookie, no guard header, no fetch metadata) exchanges it and pulls the sealed
/// providers; the connection is written to the sign-in log; the request guard lets exactly two more writes pass without its header (the
/// exchange and a linked app leaving); the link token opens the section route and the leave route and nothing else.
/// </summary>
[TestFixture]
public class AppLinkSourceApiTests
{
    private const string CodesPath = "/api/app-link/codes";
    private const string ClientsPath = "/api/app-link/clients";
    private const string ExchangePath = "/api/app-link/exchange";
    private const string SectionPath = "/api/app-link/sections/ai-providers";
    private const string LinkPath = "/api/app-link/link";
    private const string McpTokensPath = "/api/mcp/tokens";
    private const string LinkedAppName = "Dictor";
    private const string ProviderId = "app-link-test";
    private const string ApiKey = "sk-app-link-test-key-5521";
    private const string RequestNumber = "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";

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
    public async Task The_librarys_own_client_exchanges_the_code_and_pulls_the_providers()
    {
        await AddProviderAsync();
        var code = AppLinkCode.Parse(await CreateCodeAsync()).ShouldNotBeNull();
        var linked = new AppLinkSourceClient(BareClients());

        var exchanged = await linked.ExchangeAsync(code, LinkedAppName, returnOrigin: null, thisMachineOnly: false, CancellationToken.None);

        exchanged.Problem.ShouldBe(AppLinkProblem.None);
        var grant = exchanged.Grant.ShouldNotBeNull();
        grant.SourceName.ShouldBe("Auditus");
        var fetched = await linked.FetchAsync(code.Address, grant.Token, grant.LinkId, grant.LinkKey, null, null, thisMachineOnly: false, CancellationToken.None);
        fetched.Problem.ShouldBe(AppLinkProblem.None);
        var provider = fetched.Answer.ShouldNotBeNull().Content.ShouldNotBeNull().Providers.Single(shared => shared.ProviderId == ProviderId);
        (provider.ProviderId, provider.ApiKey).ShouldBe((ProviderId, ApiKey));

        await using var context = TestDatabase.CreateContext();
        var link = await context.Set<AppLinkClient>().AsNoTracking().SingleAsync();
        link.State.ShouldBe(AppLinkClientState.Active);
        var logged = await context.Set<SignInEvent>().AsNoTracking().SingleAsync(row => row.Kind == SignInEventKind.AppConnected);
        (logged.Outcome, logged.SessionId).ShouldBe((SignInEventOutcome.Succeeded, null));
        foreach (var secret in new[] { ApiKey, grant.Token, code.Format() })
        {
            _factory.Logs.AllText.ShouldNotContain(line => line.Contains(secret, StringComparison.Ordinal));
        }
    }

    [Test]
    public async Task A_link_token_opens_the_section_of_the_other_apps_which_Auditus_does_not_offer()
    {
        var code = AppLinkCode.Parse(await CreateCodeAsync()).ShouldNotBeNull();
        var linked = new AppLinkSourceClient(BareClients());
        var grant = (await linked.ExchangeAsync(code, LinkedAppName, returnOrigin: null, thisMachineOnly: false, CancellationToken.None)).Grant.ShouldNotBeNull();

        var fetched = await linked.FetchSectionAsync(
            code.Address, grant.Token, grant.LinkId, grant.LinkKey, AppLinkProtocol.AppsSection, null, thisMachineOnly: false,
            CancellationToken.None);

        var answer = fetched.Answer.ShouldNotBeNull();
        answer.State.ShouldBe(AppLinkAnswerStates.NotOffered);
        answer.Content.ShouldBeNull();
    }

    [Test]
    public async Task An_old_sign_in_gets_no_code()
    {
        await ExecuteAsync("UPDATE owner_session SET authenticated_utc = created_utc - interval '1 day', created_utc = created_utc - interval '1 day'");

        var response = await _client.PostAsync(CodesPath, null);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        response.Headers.GetValues(FreshSignInRequirement.ResponseHeaderName).Single().ShouldBe(FreshSignInRequirement.ResponseHeaderValue);
        await ShouldHaveNoLinkAsync();
    }

    [Test]
    public async Task A_recovery_session_gets_no_code_and_may_still_read_the_list()
    {
        await ExecuteAsync("UPDATE owner_session SET recovery_restricted = true");

        var response = await _client.PostAsync(CodesPath, null);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        response.Headers.GetValues(UnrestrictedSessionRequirement.ResponseHeaderName).Single()
            .ShouldBe(UnrestrictedSessionRequirement.ResponseHeaderValue);
        (await _client.GetAsync(ClientsPath)).StatusCode.ShouldBe(HttpStatusCode.OK);
        await ShouldHaveNoLinkAsync();
    }

    [Test]
    public async Task The_speech_sections_answer_only_with_the_tick_which_a_recovery_session_cannot_set()
    {
        (await _client.PostAsJsonAsync("/api/speech/glossary", new { term = "Rösti Bar" })).StatusCode.ShouldBe(HttpStatusCode.Created);
        var code = AppLinkCode.Parse(await CreateCodeAsync()).ShouldNotBeNull();
        var linked = new AppLinkSourceClient(BareClients());
        var grant = (await linked.ExchangeAsync(code, LinkedAppName, returnOrigin: null, thisMachineOnly: false, CancellationToken.None)).Grant.ShouldNotBeNull();
        var shared = $"{ClientsPath}/{grant.LinkId}/shared-settings";
        var sections = new[] { AppLinkProtocol.SpeechSection, AppLinkProtocol.SpeechGlossarySection };

        foreach (var section in sections)
        {
            var refused = await linked.FetchSectionAsync(
                code.Address, grant.Token, grant.LinkId, grant.LinkKey, section, null, thisMachineOnly: false, CancellationToken.None);
            var answer = refused.Answer.ShouldNotBeNull();
            answer.State.ShouldBe(AppLinkAnswerStates.NotGranted, section);
            answer.Content.ShouldBeNull(section);
        }

        await ExecuteAsync("UPDATE owner_session SET recovery_restricted = true");
        (await _client.PostAsync(shared, null)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await _client.DeleteAsync(shared)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        await ExecuteAsync("UPDATE owner_session SET recovery_restricted = false");
        (await _client.PostAsync(shared, null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        foreach (var section in sections)
        {
            var granted = await linked.FetchSectionAsync(
                code.Address, grant.Token, grant.LinkId, grant.LinkKey, section, null, thisMachineOnly: false, CancellationToken.None);
            var answer = granted.Answer.ShouldNotBeNull();
            answer.State.ShouldBe(AppLinkAnswerStates.Content, section);
            answer.Content.ShouldNotBeNull(section);
            if (section == AppLinkProtocol.SpeechGlossarySection)
            {
                JsonSerializer.Deserialize<List<SharedGlossaryEntry>>(answer.Content, new JsonSerializerOptions(JsonSerializerDefaults.Web))
                    .ShouldNotBeNull().Single().Term.ShouldBe("Rösti Bar");
            }
        }
    }

    [Test]
    public async Task The_provider_lock_of_the_it_refuses_a_code()
    {
        _client.Dispose();
        _factory.Dispose();
        _factory = new AuditusApiFactory(settings: new Dictionary<string, string?> { ["Auditus:Administration:ProviderSettingsLocked"] = "true" });
        _client = await _factory.CreateSignedInClientAsync();

        (await _client.PostAsync(CodesPath, null)).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        await ShouldHaveNoLinkAsync();
    }

    [Test]
    public async Task While_the_own_door_is_closed_nothing_new_is_linked_but_links_keep_working_and_can_be_ended()
    {
        await AddProviderAsync();
        var code = AppLinkCode.Parse(await CreateCodeAsync()).ShouldNotBeNull();
        var linked = new AppLinkSourceClient(BareClients());
        var grant = (await linked.ExchangeAsync(code, LinkedAppName, returnOrigin: null, thisMachineOnly: false, CancellationToken.None)).Grant.ShouldNotBeNull();
        var shared = $"{ClientsPath}/{grant.LinkId}/shared-settings";
        await ExecuteAsync("UPDATE owner_account SET own_door_mark = 'a value of a later version'");

        (await _client.PostAsync(CodesPath, null)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var fetched = await linked.FetchAsync(code.Address, grant.Token, grant.LinkId, grant.LinkKey, null, null, thisMachineOnly: false, CancellationToken.None);
        fetched.Answer.ShouldNotBeNull().State.ShouldBe(AppLinkAnswerStates.Content);
        (await _client.DeleteAsync(shared)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _client.PostAsync(shared, null)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await _client.DeleteAsync($"{ClientsPath}/{grant.LinkId}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await ExecuteAsync("UPDATE owner_account SET own_door_mark = NULL");
        (await CreateCodeAsync()).ShouldNotBeNullOrEmpty();
    }

    [Test]
    public async Task Without_a_session_no_code_is_created_and_no_client_is_listed()
    {
        using var anonymous = _factory.CreateGuardedClient(allowAutoRedirect: false);

        (await anonymous.PostAsync(CodesPath, null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.GetAsync(ClientsPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [TestCase("POST", ExchangePath + "/")]
    [TestCase("POST", "/API/app-link/exchange")]
    [TestCase("POST", "//api/app-link/exchange")]
    [TestCase("PUT", ExchangePath)]
    [TestCase("DELETE", ExchangePath)]
    [TestCase("POST", CodesPath)]
    [TestCase("POST", SectionPath)]
    public async Task Only_the_exact_exchange_post_passes_without_the_guard_header(string method, string path)
    {
        using var bare = _factory.CreateClient();

        var response = await bare.SendAsync(new HttpRequestMessage(new HttpMethod(method), "http://127.0.0.1" + path));

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task The_exchange_passes_the_guard_and_refuses_an_unknown_code_an_origin_and_a_cross_site_request()
    {
        using var bare = new HttpClient(_factory.Server.CreateHandler()) { BaseAddress = new Uri("http://127.0.0.1") };
        var body = new { codeHash = new string('0', 64), appName = LinkedAppName, publicKey = RequestNumber, proof = RequestNumber };

        (await bare.PostAsJsonAsync(ExchangePath, body)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await SendWithHeaderAsync(bare, "Origin", "http://127.0.0.1", body)).ShouldBe(HttpStatusCode.Forbidden);
        (await SendWithHeaderAsync(bare, "Sec-Fetch-Site", "cross-site", body)).ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task In_the_internet_mode_the_exchange_passes_the_guard_and_keeps_the_origin_rule()
    {
        await TestDatabase.RemoveOwnerAsync();
        var folder = Directory.CreateTempSubdirectory("auditus-app-link-").FullName;
        try
        {
            using var internet = new AuditusApiFactory(
                settings: InternetModeApiTests.InternetSettings(Path.Combine(folder, "setup-code.txt"), "172.30.0.0/24"));
            using var bare = new HttpClient(internet.Server.CreateHandler()) { BaseAddress = new Uri("https://auditus.example.org") };
            var body = new { codeHash = new string('0', 64), appName = LinkedAppName, publicKey = RequestNumber, proof = RequestNumber };

            (await bare.PostAsJsonAsync(ExchangePath, body)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await SendWithHeaderAsync(bare, "Origin", "https://evil.example", body)).ShouldBe(HttpStatusCode.Forbidden);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Test]
    public async Task The_link_token_opens_the_section_route_and_nothing_else()
    {
        var code = AppLinkCode.Parse(await CreateCodeAsync()).ShouldNotBeNull();
        var grant = (await new AppLinkSourceClient(BareClients()).ExchangeAsync(code, LinkedAppName, returnOrigin: null, thisMachineOnly: false, CancellationToken.None))
            .Grant.ShouldNotBeNull();
        var mcpResponse = await _client.PostAsJsonAsync(McpTokensPath, new { label = "laptop" });
        var mcpToken = JsonDocument.Parse(await mcpResponse.Content.ReadAsStringAsync()).RootElement.GetProperty("token").GetString();

        (await SectionAsync(_client, null)).ShouldBe(HttpStatusCode.Unauthorized);
        using var bare = new HttpClient(_factory.Server.CreateHandler()) { BaseAddress = new Uri("http://127.0.0.1") };
        (await SectionAsync(bare, mcpToken)).ShouldBe(HttpStatusCode.Unauthorized);
        (await SectionAsync(bare, grant.Token)).ShouldBe(HttpStatusCode.OK);
        bare.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", grant.Token);
        foreach (var path in new[] { ClientsPath, McpTokensPath, "/api/llm-settings/providers", "/api/notes" })
        {
            (await bare.GetAsync(path)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized, path);
        }
    }

    [Test]
    public async Task A_linked_app_ends_its_own_link_with_its_token_and_without_the_guard_header()
    {
        await AddProviderAsync();
        var code = AppLinkCode.Parse(await CreateCodeAsync()).ShouldNotBeNull();
        var linked = new AppLinkSourceClient(BareClients());
        var grant = (await linked.ExchangeAsync(code, LinkedAppName, returnOrigin: null, thisMachineOnly: false, CancellationToken.None)).Grant.ShouldNotBeNull();
        using var bare = new HttpClient(_factory.Server.CreateHandler()) { BaseAddress = new Uri("http://127.0.0.1") };

        (await LeaveAsync(bare, null)).ShouldBe(HttpStatusCode.Unauthorized);
        (await LeaveAsync(bare, "not-a-link-token")).ShouldBe(HttpStatusCode.Unauthorized);
        (await LeaveAsync(bare, grant.Token)).ShouldBe(HttpStatusCode.NoContent);

        await using var context = TestDatabase.CreateContext();
        (await context.Set<AppLinkClient>().AsNoTracking().SingleAsync()).State.ShouldBe(AppLinkClientState.Revoked);
        var fetched = await linked.FetchAsync(code.Address, grant.Token, grant.LinkId, grant.LinkKey, null, null, thisMachineOnly: false, CancellationToken.None);
        fetched.Answer.ShouldNotBeNull().State.ShouldBe(AppLinkAnswerStates.Revoked);
        fetched.Answer.Content.ShouldBeNull();
    }

    [TestCase("DELETE", LinkPath + "/")]
    [TestCase("DELETE", "/API/app-link/link")]
    [TestCase("DELETE", "//api/app-link/link")]
    [TestCase("DELETE", LinkPath + "/x")]
    [TestCase("POST", LinkPath)]
    [TestCase("PUT", LinkPath)]
    [TestCase("PATCH", LinkPath)]
    public async Task Only_the_exact_leave_delete_passes_without_the_guard_header(string method, string path)
    {
        using var bare = _factory.CreateClient();

        var response = await bare.SendAsync(new HttpRequestMessage(new HttpMethod(method), "http://127.0.0.1" + path));

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task A_cross_site_request_cannot_end_a_link()
    {
        using var bare = new HttpClient(_factory.Server.CreateHandler()) { BaseAddress = new Uri("http://127.0.0.1") };
        using var request = new HttpRequestMessage(HttpMethod.Delete, LinkPath);
        request.Headers.Add("Sec-Fetch-Site", "cross-site");

        (await bare.SendAsync(request)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task A_disconnected_app_is_told_so_and_gets_no_providers()
    {
        await AddProviderAsync();
        var code = AppLinkCode.Parse(await CreateCodeAsync()).ShouldNotBeNull();
        var linked = new AppLinkSourceClient(BareClients());
        var grant = (await linked.ExchangeAsync(code, LinkedAppName, returnOrigin: null, thisMachineOnly: false, CancellationToken.None)).Grant.ShouldNotBeNull();

        (await _client.DeleteAsync($"{ClientsPath}/{grant.LinkId}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var fetched = await linked.FetchAsync(code.Address, grant.Token, grant.LinkId, grant.LinkKey, null, null, thisMachineOnly: false, CancellationToken.None);
        fetched.Answer.ShouldNotBeNull().State.ShouldBe(AppLinkAnswerStates.Revoked);
        fetched.Answer.Content.ShouldBeNull();
    }

    [Test]
    public async Task After_a_reset_of_the_sign_in_the_connected_app_is_told_that_it_is_disconnected()
    {
        await AddProviderAsync();
        var code = AppLinkCode.Parse(await CreateCodeAsync()).ShouldNotBeNull();
        var linked = new AppLinkSourceClient(BareClients());
        var grant = (await linked.ExchangeAsync(code, LinkedAppName, returnOrigin: null, thisMachineOnly: false, CancellationToken.None)).Grant.ShouldNotBeNull();

        await using (var context = TestDatabase.CreateContext())
        {
            await new OwnerReset(context).ResetAsync(DateTime.UtcNow, false, CancellationToken.None);
        }

        var fetched = await linked.FetchAsync(code.Address, grant.Token, grant.LinkId, grant.LinkKey, null, null, thisMachineOnly: false, CancellationToken.None);
        fetched.Answer.ShouldNotBeNull().State.ShouldBe(AppLinkAnswerStates.Revoked);
        fetched.Answer.Content.ShouldBeNull();
    }

    [Test]
    public async Task Signing_out_everywhere_voids_a_waiting_code_and_keeps_the_connected_app()
    {
        await ConnectAndLeaveACodeWaitingAsync();

        (await _client.DeleteAsync("/api/session/devices")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await ShouldHaveOnlyTheConnectedAppAsync();
    }

    [Test]
    public async Task A_password_change_voids_a_waiting_code_and_keeps_the_connected_app()
    {
        await ConnectAndLeaveACodeWaitingAsync();

        var response = await _client.PostAsJsonAsync(
            "/api/session/password",
            new { currentPassword = AuditusApiFactory.TestOwnerPassword, newPassword = "another-long-test-password-7" });

        response.IsSuccessStatusCode.ShouldBeTrue();
        await ShouldHaveOnlyTheConnectedAppAsync();
    }

    private async Task ConnectAndLeaveACodeWaitingAsync()
    {
        var code = AppLinkCode.Parse(await CreateCodeAsync()).ShouldNotBeNull();
        (await new AppLinkSourceClient(BareClients()).ExchangeAsync(code, LinkedAppName, returnOrigin: null, thisMachineOnly: false, CancellationToken.None))
            .Grant.ShouldNotBeNull();
        await CreateCodeAsync();
    }

    private static async Task ShouldHaveOnlyTheConnectedAppAsync()
    {
        await using var context = TestDatabase.CreateContext();
        (await context.Set<AppLinkClient>().AsNoTracking().Select(link => link.State).ToListAsync())
            .ShouldBe([AppLinkClientState.Active]);
    }

    private IHttpClientFactory BareClients()
    {
        var clients = Substitute.For<IHttpClientFactory>();
        clients.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(_factory.Server.CreateHandler()));
        return clients;
    }

    private async Task<string> CreateCodeAsync()
    {
        var response = await _client.PostAsync(CodesPath, null);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("code").GetString()!;
    }

    private async Task AddProviderAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var protector = scope.ServiceProvider.GetRequiredService<ISecretProtector>();
        await scope.ServiceProvider.GetRequiredService<ILlmSettingsRepository>().AddProvidersAsync(
            [new LlmProviderSetting
            {
                Id = Guid.NewGuid(), ProviderId = ProviderId, ProviderName = "AppLink test", ProtectedApiKey = protector.Protect(ApiKey),
                BaseUrl = "https://llm.test/v1/", RequiresApiKey = true, IsEnabled = true, Priority = 1,
            }],
            CancellationToken.None);
    }

    private static async Task<HttpStatusCode> SendWithHeaderAsync(HttpClient client, string header, string value, object body)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, ExchangePath) { Content = JsonContent.Create(body) };
        request.Headers.Add(header, value);
        return (await client.SendAsync(request)).StatusCode;
    }

    private static async Task<HttpStatusCode> SectionAsync(HttpClient client, string? token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, SectionPath);
        request.Headers.Add("X-Kc-Link-Request", RequestNumber);
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return (await client.SendAsync(request)).StatusCode;
    }

    private static async Task<HttpStatusCode> LeaveAsync(HttpClient client, string? token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Delete, LinkPath);
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return (await client.SendAsync(request)).StatusCode;
    }

    private static async Task ExecuteAsync(string sql)
    {
        await using var context = TestDatabase.CreateContext();
        (await context.Database.ExecuteSqlRawAsync(sql)).ShouldBeGreaterThan(0);
    }

    private static async Task ShouldHaveNoLinkAsync()
    {
        await using var context = TestDatabase.CreateContext();
        (await context.Set<AppLinkClient>().CountAsync()).ShouldBe(0);
    }
}
