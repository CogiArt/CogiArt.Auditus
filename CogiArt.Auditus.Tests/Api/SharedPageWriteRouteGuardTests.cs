// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using CogiArt.Auditus.Api.Presentation.Hosting;
using CogiArt.Auditus.Api.Presentation.Security;
using CogiArt.Auditus.Tests.Integration;
using CogiArt.Common.Api.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// Which writing routes a page of several apps may use, and which it may not: every writing route of the running application stands in
/// exactly one of the two lists below, and each one is called by the signed-in owner with the origin of that page. A new route fails here until it is
/// put into a list.
/// </summary>
[TestFixture]
[NonParallelizable]
public partial class SharedPageWriteRouteGuardTests
{
    private const string FrameOrigin = "https://apps.example.org";

    private static readonly Dictionary<string, string?> Framed = new()
    {
        [AuditusHostingProfile.FrameOriginsKey + ":0"] = FrameOrigin,
    };

    private static readonly string[] Taken =
    [
        "DELETE /api/app-link/clients/{clientId:guid}/shared-settings",
        "DELETE /api/assistant/actions/{pendingId:guid}",
        "DELETE /api/assistant/history",
        "DELETE /api/notes/{messageRefId:guid}/done",
        "DELETE /api/notes/{messageRefId:guid}/kept-open",
        "DELETE /api/speech/glossary/{id:guid}",
        "DELETE /api/speech/settings/cloud-consent",
        "POST /api/app-link/sign-in/finish",
        "POST /api/app-link/sign-in/fresh/start",
        "POST /api/app-link/sign-in/start",
        "POST /api/assistant/actions/log/{logId:guid}/undo",
        "POST /api/assistant/actions/{pendingId:guid}/confirm",
        "POST /api/assistant/turns",
        "POST /api/assistant/welcome",
        "POST /api/briefing/seen",
        "POST /api/llm/shared/offer",
        "POST /api/notes/done",
        "POST /api/notes/{messageRefId:guid}/open-link",
        "POST /api/notes/{messageRefId:guid}/recheck",
        "POST /api/pipeline/run",
        "POST /api/pipeline/start",
        "POST /api/session/logout",
        "POST /api/speech/glossary",
        "POST /api/speech/synthesize",
        "POST /api/speech/transcribe",
        "PUT /api/notes/{messageRefId:guid}/done",
        "PUT /api/notes/{messageRefId:guid}/kept-open",
        "PUT /api/owner-notifications/language",
        "PUT /api/preferences/language",
        "PUT /api/preferences/theme",
        "PUT /api/settings/briefing",
        "PUT /api/settings/note-language/ui-language",
        "PUT /api/settings/polling",
        "PUT /api/speech/glossary/{id:guid}",
        "PUT /api/speech/voice/spoken-replies",
    ];

    private static readonly string[] Refused =
    [
        "DELETE /api/app-link/clients/{clientId:guid}",
        "DELETE /api/app-link/link",
        "DELETE /api/channel-plugins/{id}",
        "DELETE /api/discourse-accounts/authorisations/{attemptId:guid}",
        "DELETE /api/llm/models/{modelId}",
        "DELETE /api/llm/providers/{providerId}",
        "DELETE /api/llm/shared/choice",
        "DELETE /api/mcp/tokens/{tokenId:guid}",
        "DELETE /api/microsoft-sign-in/settings",
        "DELETE /api/misskey-accounts/authorisations/{attemptId:guid}",
        "DELETE /api/owner-notifications/pairing",
        "DELETE /api/owner-notifications/recipient",
        "DELETE /api/private-destinations/{id:guid}",
        "DELETE /api/profile/picture",
        "DELETE /api/sender-block-rules/{id:guid}",
        "DELETE /api/session/devices",
        "DELETE /api/session/devices/{id:guid}",
        "DELETE /api/session/locks",
        "DELETE /api/session/passkeys/{id:guid}",
        "DELETE /api/session/pending-changes",
        "DELETE /api/session/pending-changes/notice",
        "DELETE /api/setup-playbook/run",
        "DELETE /api/source-accounts/{id:guid}",
        "DELETE /api/vault",
        "DELETE /api/vault/device/entries/{id:guid}",
        "DELETE /api/vault/devices/{id:guid}",
        "DELETE /api/vault/devices/{id:guid}/record",
        "POST /api/app-link/clients/{clientId:guid}/shared-settings",
        "POST /api/app-link/codes",
        "POST /api/app-link/exchange",
        "POST /api/app-link/sign-in/once",
        "POST /api/app-link/sign-in/once/notices/{id:guid}/seen",
        "POST /api/channel-plugins",
        "POST /api/channel-plugins/preview",
        "POST /api/channel-setup/auto-open",
        "POST /api/channel-setup/choose",
        "POST /api/channel-setup/discard",
        "POST /api/channel-setup/finish",
        "POST /api/channel-setup/postpone",
        "POST /api/channel-setup/skip/{kind}",
        "POST /api/discourse-accounts/authorisations",
        "POST /api/discourse-accounts/authorisations/{attemptId:guid}/poll",
        "POST /api/discourse-accounts/{accountId:guid}/authorisations",
        "POST /api/hacker-news-accounts",
        "POST /api/linked-device-helpers/signal/install",
        "POST /api/linked-device-links",
        "POST /api/linked-device-links/accounts/{accountId:guid}",
        "POST /api/linked-device-links/{linkId:guid}",
        "POST /api/linked-device-links/{linkId:guid}/cancel",
        "POST /api/linked-device-sessions/{accountId:guid}/restart",
        "POST /api/llm/models",
        "POST /api/llm/models/sync",
        "POST /api/llm/providers",
        "POST /api/llm/providers/discover",
        "POST /api/llm/providers/{providerId}/models/sync",
        "POST /api/mailbox-settings/proposal",
        "POST /api/mastodon-accounts",
        "POST /api/mcp/tokens",
        "POST /api/microsoft-sign-ins",
        "POST /api/microsoft-sign-ins/accounts/{accountId:guid}",
        "POST /api/microsoft-sign-ins/accounts/{accountId:guid}/open-links",
        "POST /api/microsoft-sign-ins/{signInId:guid}/complete",
        "POST /api/misskey-accounts/authorisations",
        "POST /api/misskey-accounts/authorisations/{attemptId:guid}/poll",
        "POST /api/misskey-accounts/{accountId:guid}/authorisations",
        "POST /api/owner-notifications/pairing",
        "POST /api/owner-notifications/pairing/check",
        "POST /api/owner-notifications/pairing/confirm",
        "POST /api/owner-notifications/test",
        "POST /api/plugin-accounts",
        "POST /api/private-destinations",
        "POST /api/private-destinations/resolve",
        "POST /api/sender-block-rules",
        "POST /api/sender-block-rules/by-sender",
        "POST /api/session/login",
        "POST /api/session/passkey",
        "POST /api/session/passkey/options",
        "POST /api/session/passkeys",
        "POST /api/session/passkeys/options",
        "POST /api/session/password",
        "POST /api/session/pending-changes/cancel",
        "POST /api/session/recovery-codes",
        "POST /api/session/setup",
        "POST /api/session/setup/authenticator",
        "POST /api/session/setup/code",
        "POST /api/session/setup/passkey/options",
        "POST /api/session/step-up",
        "POST /api/session/step-up/passkey",
        "POST /api/session/step-up/passkey/options",
        "POST /api/session/totp",
        "POST /api/session/totp/disable",
        "POST /api/session/totp/enrolment",
        "POST /api/setup-playbook/run",
        "POST /api/setup-playbook/run/provider",
        "POST /api/slack-accounts",
        "POST /api/source-accounts",
        "POST /api/source-accounts/{id:guid}/sign-in-halt/release",
        "POST /api/source-accounts/{id:guid}/test",
        "POST /api/speech/models/install",
        "POST /api/speech/settings/cloud-consent",
        "POST /api/telegram-sign-ins",
        "POST /api/telegram-sign-ins/accounts/{accountId:guid}",
        "POST /api/telegram-sign-ins/{signInId:guid}/cancel",
        "POST /api/telegram-sign-ins/{signInId:guid}/code",
        "POST /api/telegram-sign-ins/{signInId:guid}/code/resend",
        "POST /api/telegram-sign-ins/{signInId:guid}/password",
        "POST /api/vault/device/entries",
        "POST /api/vault/device/pair",
        "POST /api/vault/pairing-code",
        "POST /mcp/",
        "PUT /api/channel-plugins/{id}/enabled",
        "PUT /api/llm/models/{modelId}/default",
        "PUT /api/llm/models/{modelId}/enabled",
        "PUT /api/llm/providers/{providerId}",
        "PUT /api/llm/shared/choice",
        "PUT /api/mastodon-accounts/{id:guid}/token",
        "PUT /api/mcp-access",
        "PUT /api/microsoft-sign-in/settings",
        "PUT /api/owner-notifications/settings",
        "PUT /api/plugin-accounts/{id:guid}/secret",
        "PUT /api/private-destinations/{id:guid}",
        "PUT /api/profile/picture",
        "PUT /api/sender-block-rules/{id:guid}",
        "PUT /api/session/passkeys/{id:guid}",
        "PUT /api/settings",
        "PUT /api/slack-accounts/{id:guid}/token",
        "PUT /api/source-accounts/{id:guid}/connection",
        "PUT /api/source-accounts/{id:guid}/display-name",
        "PUT /api/source-accounts/{id:guid}/icon",
        "PUT /api/source-accounts/{id:guid}/open-links-declined",
        "PUT /api/source-accounts/{id:guid}/password",
        "PUT /api/source-accounts/{id:guid}/processing-mode",
        "PUT /api/source-accounts/{id:guid}/step-back-when-answered",
        "PUT /api/source-accounts/{id:guid}/step-back-when-read",
        "PUT /api/speech/settings",
        "PUT /api/vault/device/entries/{id:guid}",
        "PUT /api/vault/device/vault/key",
        "PUT /api/vault/devices/{id:guid}",
    ];


    /// <summary>A route that names no method takes every one; it stands in the lists with this word and is called as a POST.</summary>
    private const string AnyMethod = "ANY";

    /// <summary>The routes that name no method: the two answers for a path no route has, and the door for connected tools.</summary>
    private static readonly string[] EveryMethod =
    [
        "ANY /api/vault/device/{**rest}",
        "ANY /api/{**path}",
        "ANY /mcp",
    ];

    private const string ConnectedToolsRoute = "POST /mcp/";

    private AuditusApiFactory _factory = null!;
    private HttpClient _signedIn = null!;

    [OneTimeSetUp]
    public async Task StartTheApplication()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.EndSessionsAsync();
        await TestDatabase.RemoveOwnerAsync();
        _factory = new AuditusApiFactory(settings: Framed);
        _signedIn = await SignedInFromTheFrameAsync();
    }

    [OneTimeTearDown]
    public async Task StopTheApplication()
    {
        _signedIn.Dispose();
        await _factory.DisposeAsync();
        await TestDatabase.RemoveOwnerAsync();
    }

    [Test]
    public void Every_writing_route_stands_in_exactly_one_of_the_two_lists()
    {
        var live = _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .SelectMany(endpoint => (endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods is { Count: > 0 } named ? named : [AnyMethod])
                .Where(method => !HttpMethods.IsGet(method) && !HttpMethods.IsHead(method) && !HttpMethods.IsOptions(method))
                .Select(method => $"{method} /{endpoint.RoutePattern.RawText!.TrimStart('/')}"))
            .Distinct()
            .Order(StringComparer.Ordinal)
            .ToList();

        Taken.Intersect(Refused).ShouldBeEmpty();
        live.ShouldBe(Taken.Concat(Refused).Concat(EveryMethod).Order(StringComparer.Ordinal).ToList(), string.Join("\n", live));
    }

    [TestCaseSource(nameof(Taken))]
    public async Task A_route_in_the_first_list_is_taken_from_the_shared_page(string route)
    {
        using var client = await SignedInFromTheFrameAsync();

        var response = await CallAsync(client, route);

        response.StatusCode.ShouldNotBe(HttpStatusCode.Forbidden);
    }

    [TestCaseSource(nameof(Refused))]
    public async Task A_route_in_the_second_list_is_refused_to_the_shared_page(string route)
    {
        var response = await CallAsync(_signedIn, route);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        // The door for connected tools is closed to another origin by its own gate, which names no page to go to.
        if (route != ConnectedToolsRoute)
        {
            response.Headers.GetValues(FreshSignInRequirement.OwnPageHeaderName).ShouldHaveSingleItem().ShouldBe(FreshSignInRequirement.OwnPageHeaderValue);
        }
    }

    [TestCaseSource(nameof(EveryMethod))]
    public async Task A_route_without_a_named_method_does_nothing_for_the_shared_page(string route)
    {
        var response = await CallAsync(_signedIn, route);

        response.IsSuccessStatusCode.ShouldBeFalse();
    }

    private async Task<HttpClient> SignedInFromTheFrameAsync()
    {
        var client = _factory.CreateGuardedClient();
        client.DefaultRequestHeaders.Add(HeaderNames.Origin, client.BaseAddress!.GetLeftPart(UriPartial.Authority));
        await AuditusApiFactory.SignInAsync(client);
        client.DefaultRequestHeaders.Remove(HeaderNames.Origin);
        client.DefaultRequestHeaders.Add(HeaderNames.Origin, FrameOrigin);
        return client;
    }

    private static async Task<HttpResponseMessage> CallAsync(HttpClient client, string route)
    {
        var parts = route.Split(' ');
        using var request = new HttpRequestMessage(parts[0] == AnyMethod ? HttpMethod.Post : new HttpMethod(parts[0]), Parameter().Replace(parts[1], Guid.NewGuid().ToString()))
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json"),
        };
        return await client.SendAsync(request);
    }

    [GeneratedRegex(@"\{[^}]+\}")]
    private static partial Regex Parameter();
}
