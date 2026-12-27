// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Net.Mime;
using System.Text;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Presentation.Security;
using CogiArt.Auditus.Tests.Integration;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.Speech.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The routes that give a new access, set a secret or send content to a new destination, through the real pipeline: an older sign-in is
/// answered with the mark of the step-up. A change that does none of that asks nothing. A session of the other app is asked to confirm
/// there and goes through afterwards.
/// </summary>
[TestFixture]
[NonParallelizable]
public class NewAccessFreshSignInApiTests
{
    private const string Id = "00000000-0000-0000-0000-000000000001";
    private const string ProviderId = "new-access";
    private const string ModelId = "new-access-model";
    private const string SpeechPath = "/api/speech/settings";
    private const string AccountsPath = "/api/source-accounts";
    private const string Summarised = nameof(SourceProcessingMode.Distill);
    private const string Notified = nameof(SourceProcessingMode.NotifyOnly);
    private const string WithoutBots = "WithoutBots";
    private const string ToAi = $$"""{"mode":"{{Summarised}}"}""";
    private const string ToAiWithBots = $$"""{"mode":"{{Summarised}}","includeBotMessages":true}""";
    private const string AgeSql =
        "UPDATE owner_session SET authenticated_utc = created_utc - interval '1 day', created_utc = created_utc - interval '1 day'";

    private static readonly object Mailbox = new
    {
        displayName = "Private", host = "imap.example.org", port = 993, useSsl = true, userName = "a@example.org", password = "pw",
    };

    private static readonly TestCaseData[] NewAccessRoutes =
    [
        Route("POST", AccountsPath, Mailbox),
        Route("PUT", $"{AccountsPath}/{Id}/password", new { password = "pw" }),
        Route("PUT", $"{AccountsPath}/{Id}/connection",
            new { host = "imap.example.org", port = 993, useSsl = true, userName = "a@example.org" }),
        Route("POST", "/api/mastodon-accounts", new { instance = "mastodon.example", accessToken = "token-0123456789abcdef" }),
        Route("PUT", $"/api/mastodon-accounts/{Id}/token", new { accessToken = "token-0123456789abcdef" }),
        Route("POST", "/api/slack-accounts", new { userToken = "xoxp-0123456789abcdef" }),
        Route("PUT", $"/api/slack-accounts/{Id}/token", new { userToken = "xoxp-0123456789abcdef" }),
        Route("POST", "/api/plugin-accounts", new { pluginId = "none", values = new Dictionary<string, string>() }),
        Route("PUT", $"/api/plugin-accounts/{Id}/secret", new { values = new Dictionary<string, string>() }),
        Route("POST", "/api/telegram-sign-ins",
            new { apiId = "12345", apiHash = "0123456789abcdef0123456789abcdef", phoneNumber = "+41791234567" }),
        Route("POST", $"/api/telegram-sign-ins/accounts/{Id}", new { phoneNumber = "+41791234567" }),
        Route("POST", "/api/microsoft-sign-ins", new { displayName = "Work", mailboxAddress = "a@example.org" }),
        Route("POST", $"/api/microsoft-sign-ins/accounts/{Id}", null),
        Route("POST", $"/api/microsoft-sign-ins/accounts/{Id}/open-links", null),
        Route("POST", "/api/discourse-accounts/authorisations", new { forum = "forum.example.org" }),
        Route("POST", $"/api/discourse-accounts/{Id}/authorisations", null),
        Route("POST", "/api/misskey-accounts/authorisations", new { server = "misskey.example.org" }),
        Route("POST", $"/api/misskey-accounts/{Id}/authorisations", null),
        Route("POST", "/api/linked-device-links", new { network = "Signal", method = "Qr" }),
        Route("POST", $"/api/linked-device-links/accounts/{Id}", new { method = "Qr" }),
        Route("POST", "/api/llm/models", new { modelId = "m", modelName = "M", apiModelId = "m", providerId = ProviderId }),
    ];

    private AuditusApiFactory _factory = null!;
    private HttpClient _client = null!;
    private AliveAtHouseHandler _house = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.EndSessionsAsync();
        await TestDatabase.RemoveOwnerAsync();
        _house = new AliveAtHouseHandler();
        _factory = new AuditusApiFactory(services => services
            .AddHttpClient(AppLinkHttpClientNames.SourceOfThisServer).ConfigurePrimaryHttpMessageHandler(() => _house));
        _client = await _factory.CreateSignedInClientAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        _client.Dispose();
        _factory.Dispose();
        _house.Dispose();
        await TestDatabase.RemoveOwnerAsync();
        await TestDatabase.ResetAsync();
    }

    [TestCaseSource(nameof(NewAccessRoutes))]
    public async Task An_older_sign_in_is_asked_to_confirm(string method, string path, object? body)
    {
        await ExecuteAsync(AgeSql);

        ShouldAskToConfirm(await SendAsync(method, path, body));
    }

    [TestCaseSource(nameof(NewAccessRoutes))]
    public async Task A_session_of_the_other_app_confirms_there_and_goes_through(string method, string path, object? body)
    {
        var sessionId = await MakeDerivedAsync();
        await ExecuteAsync(AgeSql);
        ShouldAskToConfirm(await SendAsync(method, path, body));
        _house.Questions.ShouldBe(0);

        await ConfirmAtHouseAsync(sessionId);
        var response = await SendAsync(method, path, body);

        ShouldNotBeRefusedForTheSignIn(response);
        _house.Questions.ShouldBeGreaterThan(0);
    }

    [Test]
    public async Task A_restricted_session_with_a_fresh_sign_in_still_adds_an_account()
    {
        await ExecuteAsync("UPDATE owner_session SET recovery_restricted = true");

        (await SendAsync("POST", AccountsPath, Mailbox)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task A_restricted_session_of_the_other_app_neither_adds_an_account_nor_a_model(bool older)
    {
        await MakeDerivedAsync();
        await ExecuteAsync("UPDATE owner_session SET recovery_restricted = true");
        if (older)
        {
            await ExecuteAsync(AgeSql);
        }

        ShouldAnswerRestricted(await SendAsync("POST", AccountsPath, Mailbox));
        ShouldAnswerRestricted(await SendAsync("POST", "/api/llm/models",
            new { modelId = "m", modelName = "M", apiModelId = "m", providerId = ProviderId }));
        _house.Questions.ShouldBe(0);
    }

    [TestCase(Notified, ToAi)]
    [TestCase(WithoutBots, ToAiWithBots)]
    public async Task A_session_of_the_other_app_confirms_before_more_of_a_chat_account_reaches_the_AI(string stored, string body)
    {
        var account = await SeedChatAccountAsync(stored);
        var sessionId = await MakeDerivedAsync();
        await ExecuteAsync(AgeSql);
        ShouldAskToConfirm(await PutModeAsync(account, body));
        await ShouldStayAsync(account, stored);

        await ConfirmAtHouseAsync(sessionId);

        (await PutModeAsync(account, body)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        _house.Questions.ShouldBeGreaterThan(0);
    }

    [Test]
    public async Task A_session_of_the_other_app_confirms_before_a_model_is_switched_on()
    {
        await AddModelAsync();
        (await PutEnabledAsync(false)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var sessionId = await MakeDerivedAsync();
        await ExecuteAsync(AgeSql);
        ShouldAskToConfirm(await PutEnabledAsync(true));

        await ConfirmAtHouseAsync(sessionId);

        (await PutEnabledAsync(true)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        _house.Questions.ShouldBeGreaterThan(0);
    }

    [TestCase(Notified, ToAi)]
    [TestCase(WithoutBots, ToAiWithBots)]
    public async Task An_older_sign_in_may_not_send_more_of_a_chat_account_to_the_AI(string stored, string body)
    {
        var account = await SeedChatAccountAsync(stored);
        await ExecuteAsync(AgeSql);

        ShouldAskToConfirm(await PutModeAsync(account, body));

        await ShouldStayAsync(account, stored);
    }

    [TestCase(Summarised, $$"""{"mode":"{{Notified}}"}""")]
    [TestCase(Summarised, $$"""{"mode":"{{Summarised}}","notifyPreviewEnabled":false}""")]
    [TestCase(Summarised, $$"""{"mode":"{{Summarised}}","includeBotMessages":false}""")]
    [TestCase(Summarised, ToAiWithBots)]
    [TestCase(Notified, $$"""{"mode":"{{Notified}}","includeBotMessages":true,"notifyPreviewEnabled":false}""")]
    public async Task A_processing_change_that_sends_nothing_more_asks_nothing(string stored, string body)
    {
        var account = await SeedChatAccountAsync(stored);
        await ExecuteAsync(AgeSql);

        (await PutModeAsync(account, body)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task An_older_sign_in_may_switch_a_model_off_but_not_on_again()
    {
        await AddModelAsync();
        await ExecuteAsync(AgeSql);

        (await PutEnabledAsync(true)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await PutEnabledAsync(false)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        ShouldAskToConfirm(await PutEnabledAsync(true));

        await using var context = TestDatabase.CreateContext();
        (await context.LlmModelSettings.AsNoTracking().SingleAsync(model => model.ModelId == ModelId)).IsEnabled.ShouldBeFalse();
    }

    [Test]
    public async Task An_older_sign_in_may_not_switch_the_AI_correction_on_but_may_save_and_switch_off()
    {
        (await PutSpeechAsync(new { engine = nameof(SpeechEngine.LocalStt), aiCorrection = false }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await ExecuteAsync(AgeSql);

        (await PutSpeechAsync(new { engine = nameof(SpeechEngine.LocalStt), aiCorrection = false }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        ShouldAskToConfirm(await PutSpeechAsync(new { engine = nameof(SpeechEngine.LocalStt), aiCorrection = true }));
        ShouldAskToConfirm(await PutSpeechAsync(new { engine = nameof(SpeechEngine.LocalStt), recognitionModel = SpeechModelIds.CloudGroq }));
        (await PutSpeechAsync(new { engine = nameof(SpeechEngine.None) })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private static TestCaseData Route(string method, string path, object? body) =>
        new TestCaseData(method, path, body).SetArgDisplayNames(method, path);

    private async Task<HttpResponseMessage> SendAsync(string method, string path, object? body)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await _client.SendAsync(request);
    }

    private Task<HttpResponseMessage> PutModeAsync(Guid account, string body) =>
        _client.PutAsync(
            $"{AccountsPath}/{account}/processing-mode", new StringContent(body, Encoding.UTF8, MediaTypeNames.Application.Json));

    private Task<HttpResponseMessage> PutEnabledAsync(bool enabled) =>
        _client.PutAsJsonAsync($"/api/llm/models/{ModelId}/enabled", new { isEnabled = enabled });

    private Task<HttpResponseMessage> PutSpeechAsync(object body) => _client.PutAsJsonAsync(SpeechPath, body);

    private async Task AddModelAsync()
    {
        (await _client.PostAsJsonAsync("/api/llm/providers", new
        {
            providerId = ProviderId, providerName = "New access", apiKey = "sk-new-access-key-5512", requiresApiKey = true,
            baseUrl = "https://api.groq.com/openai/v1", apiVersion = "v1", isEnabled = true, priority = 1,
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _client.PostAsJsonAsync("/api/llm/models", new { modelId = ModelId, modelName = "Model", apiModelId = "model", providerId = ProviderId }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private static async Task<Guid> SeedChatAccountAsync(string stored)
    {
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Slack, AuthKind = SourceAuthKind.SlackUserToken, DisplayName = "A", Host = "h",
            UserName = "u", ProtectedSecret = "x", IsEnabled = true, CreatedUtc = DateTime.UtcNow, ExternalTeamId = "T0TEAM01",
            ExternalUserId = "U0SELF01",
            ProcessingMode = ModeOf(stored), IncludeBotMessages = stored != WithoutBots,
        };
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(account);
        await context.SaveChangesAsync();
        return account.Id;
    }

    private static async Task ShouldStayAsync(Guid accountId, string stored)
    {
        await using var context = TestDatabase.CreateContext();
        var account = await context.SourceAccounts.AsNoTracking().SingleAsync(known => known.Id == accountId);
        account.ProcessingMode.ShouldBe(ModeOf(stored));
        account.IncludeBotMessages.ShouldBe(stored != WithoutBots);
    }

    private static SourceProcessingMode ModeOf(string stored) =>
        stored == Notified ? SourceProcessingMode.NotifyOnly : SourceProcessingMode.Distill;

    private async Task<Guid> MakeDerivedAsync()
    {
        Guid sessionId;
        await using (var context = TestDatabase.CreateContext())
        {
            await context.OwnerSessions.ExecuteUpdateAsync(setters => setters.SetProperty(session => session.AuthMethod, OwnerAuthMethod.House));
            sessionId = await context.OwnerSessions.Select(session => session.Id).SingleAsync();
        }

        _house.LinkId = await HouseSignInRows.SeedAsync(
            sessionId, DateTime.UtcNow, _factory.Services.GetRequiredService<AppLinkSecretProtector>(), secretText: AliveAtHouseHandler.LinkKey);
        return sessionId;
    }

    private async Task ConfirmAtHouseAsync(Guid sessionId)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        (await scope.ServiceProvider.GetRequiredService<ISignInAppSessions>().ConfirmAtSourceAsync(sessionId, DateTime.UtcNow))
            .ShouldBeTrue();
        _house.ResetQuestions();
    }

    private static void ShouldAskToConfirm(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        response.Headers.GetValues(FreshSignInRequirement.ResponseHeaderName).ShouldBe([FreshSignInRequirement.ResponseHeaderValue]);
    }

    private static void ShouldAnswerRestricted(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        response.Headers.GetValues(UnrestrictedSessionRequirement.ResponseHeaderName)
            .ShouldBe([UnrestrictedSessionRequirement.ResponseHeaderValue]);
        response.Headers.Contains(FreshSignInRequirement.ResponseHeaderName).ShouldBeFalse();
    }

    private static void ShouldNotBeRefusedForTheSignIn(HttpResponseMessage response)
    {
        response.StatusCode.ShouldNotBe(HttpStatusCode.Unauthorized);
        response.StatusCode.ShouldNotBe(HttpStatusCode.Forbidden);
        response.Headers.Contains(FreshSignInRequirement.ResponseHeaderName).ShouldBeFalse();
    }

    private static async Task ExecuteAsync(string sql)
    {
        await using var context = TestDatabase.CreateContext();
        (await context.Database.ExecuteSqlRawAsync(sql)).ShouldBeGreaterThan(0);
    }
}
