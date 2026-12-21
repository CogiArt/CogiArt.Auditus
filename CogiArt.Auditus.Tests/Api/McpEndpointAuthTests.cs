// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Common.Api.Mcp;
using CogiArt.Common.Api.Mcp.Auth;
using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Auditus.Api.Domain.Constants;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The sign-in rows of the MCP status matrix on the whole application (<see cref="McpPipelineTestHost"/>, library sign-in, real
/// loopback address), with the switch on: without a token, with a malformed, unknown, revoked or expired token the answer is the same
/// 401 with <c>WWW-Authenticate: Bearer</c> and an empty body; a POST without a JSON body is 415 with or without a token; a valid token
/// reaches the SDK and opens no other route; the last use is written once a minute; the failure brake refuses a client after 20
/// failures with 429 (on loopback a well-formed token is its own client, so a valid token of the same machine still passes, and a
/// request without any header is never counted) until its window ends; the MCP policy accepts only the token scheme and the fallback
/// policy only the cookie. The rows that need the owner routes (the session cookie on <c>/mcp</c>, a token created by the owner) are in
/// <see cref="McpApplicationWiringTests"/>.
/// </summary>
[TestFixture]
public class McpEndpointAuthTests
{
    private const string Path = "/mcp";
    private const int FailuresPerWindow = 20;
    private const int FailureWindowSeconds = 60;
    private const string MalformedKey = "auditus_mcp_short";

    private McpPipelineTestHost _host = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp() => _host = await McpPipelineTestHost.StartAsync();

    [OneTimeTearDown]
    public async Task OneTimeTearDown() => await _host.DisposeAsync();

    [SetUp]
    public async Task SetUp()
    {
        await _host.ResetAsync();
        _host.Settings.Enabled = true;
    }

    [Test]
    public async Task Without_a_token_the_answer_is_401_with_a_bare_bearer_challenge()
    {
        var response = await PostAsync(authorization: null);

        await ShouldBeChallengedAsync(response);
    }

    [Test]
    public async Task A_malformed_an_unknown_a_revoked_and_an_expired_token_get_the_identical_answer()
    {
        var now = _host.NowUtc;
        var (revoked, _) = await _host.Tokens.AddAsync(now.AddDays(-1), revokedUtc: now.AddMinutes(-1));
        var (expired, _) = await _host.Tokens.AddAsync(now.AddDays(-91), expiresUtc: now.AddSeconds(-1));
        var unknown = NewUnknownKey();
        var wrongPrefix = "other_mcp_" + unknown[McpDefaults.TokenPrefix.Length..] + "xx";

        foreach (var key in new[] { wrongPrefix, unknown, revoked, expired })
        {
            var response = await PostAsync($"Bearer {key}");

            await ShouldBeChallengedAsync(response);
        }
    }

    [Test]
    public async Task A_post_without_a_body_or_a_json_type_is_415_with_or_without_a_token()
    {
        var (plainKey, _) = await _host.Tokens.AddAsync(_host.NowUtc);
        using var empty = new HttpRequestMessage(HttpMethod.Post, Path);
        using var plain = new HttpRequestMessage(HttpMethod.Post, Path) { Content = new StringContent("{}") };
        using var plainWithToken = new HttpRequestMessage(HttpMethod.Post, Path) { Content = new StringContent("{}") };
        plainWithToken.Headers.TryAddWithoutValidation(HeaderNames.Authorization, $"Bearer {plainKey}");

        foreach (var request in new[] { empty, plain, plainWithToken })
        {
            var response = await _host.Client.SendAsync(request);

            response.StatusCode.ShouldBe(HttpStatusCode.UnsupportedMediaType);
            (await response.Content.ReadAsByteArrayAsync()).ShouldBeEmpty();
            response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
        }
    }

    [Test]
    public async Task A_valid_token_reaches_the_sdk()
    {
        var (plainKey, _) = await _host.Tokens.AddAsync(_host.NowUtc);

        await using var client = await _host.ConnectAsync(plainKey);

        client.ServerCapabilities.ShouldNotBeNull();
    }

    [Test]
    public async Task A_token_is_refused_on_the_next_request_after_it_was_revoked()
    {
        var (plainKey, token) = await _host.Tokens.AddAsync(_host.NowUtc);
        (await PostAsync($"Bearer {plainKey}")).StatusCode.ShouldNotBe(HttpStatusCode.Unauthorized);

        await _host.Tokens.RevokeAsync(token.Id, _host.NowUtc);

        await ShouldBeChallengedAsync(await PostAsync($"Bearer {plainKey}"));
    }

    [Test]
    public async Task A_valid_token_opens_no_other_route()
    {
        var (plainKey, _) = await _host.Tokens.AddAsync(_host.NowUtc);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/notes");
        request.Headers.Add(HeaderNames.Authorization, $"Bearer {plainKey}");

        var response = await _host.Client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task The_last_use_is_written_once_within_a_minute_and_again_after_it()
    {
        var (plainKey, token) = await _host.Tokens.AddAsync(_host.NowUtc);
        var first = _host.NowUtc;

        await PostAsync($"Bearer {plainKey}");
        await PostAsync($"Bearer {plainKey}");
        (await _host.Tokens.LastUsedOfAsync(token.Id)).ShouldBe(first);

        _host.Clock.Advance(TimeSpan.FromSeconds(KcMcpOptions.DefaultLastUsedWriteIntervalSeconds / 2));
        await PostAsync($"Bearer {plainKey}");
        (await _host.Tokens.LastUsedOfAsync(token.Id)).ShouldBe(first);

        _host.Clock.Advance(TimeSpan.FromSeconds(KcMcpOptions.DefaultLastUsedWriteIntervalSeconds / 2 + 1));
        await PostAsync($"Bearer {plainKey}");
        (await _host.Tokens.LastUsedOfAsync(token.Id)).ShouldBe(_host.NowUtc);
    }

    [Test]
    public async Task After_twenty_failures_of_one_unknown_token_it_is_429_and_a_valid_token_from_the_same_machine_still_passes()
    {
        var (plainKey, _) = await _host.Tokens.AddAsync(_host.NowUtc);
        var unknown = NewUnknownKey();
        for (var attempt = 0; attempt < FailuresPerWindow; attempt++)
        {
            (await PostAsync($"Bearer {unknown}")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        var throttled = await PostAsync($"Bearer {unknown}");
        var withoutToken = await PostAsync(authorization: null);
        var valid = await PostAsync($"Bearer {plainKey}");

        throttled.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        throttled.Headers.WwwAuthenticate.ShouldBeEmpty();
        withoutToken.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        valid.StatusCode.ShouldNotBe(HttpStatusCode.Unauthorized);
        valid.StatusCode.ShouldNotBe(HttpStatusCode.TooManyRequests);
    }

    [Test]
    public async Task After_twenty_malformed_tokens_the_address_is_429_also_without_a_token_and_a_valid_token_still_passes()
    {
        var (plainKey, _) = await _host.Tokens.AddAsync(_host.NowUtc);
        for (var attempt = 0; attempt < FailuresPerWindow; attempt++)
        {
            (await PostAsync($"Bearer {MalformedKey}")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        var throttled = await PostAsync($"Bearer {MalformedKey}");
        var withoutToken = await PostAsync(authorization: null);
        var valid = await PostAsync($"Bearer {plainKey}");

        throttled.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        throttled.Headers.WwwAuthenticate.ShouldBeEmpty();
        withoutToken.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        valid.StatusCode.ShouldNotBe(HttpStatusCode.Unauthorized);
        valid.StatusCode.ShouldNotBe(HttpStatusCode.TooManyRequests);
    }

    [Test]
    public async Task A_request_without_any_header_is_never_counted()
    {
        for (var attempt = 0; attempt <= FailuresPerWindow * 2; attempt++)
        {
            await ShouldBeChallengedAsync(await PostAsync(authorization: null));
        }
    }

    [Test]
    public async Task The_failure_window_ends_after_a_minute()
    {
        var unknown = NewUnknownKey();
        for (var attempt = 0; attempt <= FailuresPerWindow; attempt++)
        {
            await PostAsync($"Bearer {unknown}");
        }

        (await PostAsync($"Bearer {unknown}")).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        _host.Clock.Advance(TimeSpan.FromSeconds(FailureWindowSeconds));

        await ShouldBeChallengedAsync(await PostAsync($"Bearer {unknown}"));
    }

    [Test]
    public async Task The_mcp_policy_accepts_only_the_token_scheme_and_the_fallback_only_the_cookie()
    {
        var policies = _host.Services.GetRequiredService<IAuthorizationPolicyProvider>();

        var mcp = (await policies.GetPolicyAsync(KcMcpAuthentication.PolicyName)).ShouldNotBeNull();
        var fallback = (await policies.GetFallbackPolicyAsync()).ShouldNotBeNull();

        mcp.AuthenticationSchemes.ShouldBe([KcMcpAuthentication.SchemeName]);
        fallback.AuthenticationSchemes.ShouldBe([CookieAuthenticationDefaults.AuthenticationScheme]);
    }

    [Test]
    public async Task No_log_line_carries_the_token_or_its_hash()
    {
        var (plainKey, token) = await _host.Tokens.AddAsync(_host.NowUtc);
        var unknown = NewUnknownKey();

        await PostAsync($"Bearer {plainKey}");
        await PostAsync($"Bearer {unknown}");

        var text = string.Join('\n', _host.Logs.AllText);
        text.ShouldNotContain(plainKey);
        text.ShouldNotContain(unknown);
        text.ShouldNotContain(token.TokenHash);
        text.ShouldNotContain(McpTokenGenerator.Hash(unknown));
        text.ShouldNotContain(plainKey[McpDefaults.TokenPrefix.Length..]);
    }

    private static string NewUnknownKey() => McpTokenGenerator.Generate(McpDefaults.TokenPrefix).PlainKey;

    private async Task<HttpResponseMessage> PostAsync(string? authorization)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Path) { Content = McpPipelineTestHost.JsonBody() };
        if (authorization is not null)
        {
            request.Headers.TryAddWithoutValidation(HeaderNames.Authorization, authorization);
        }

        return await _host.Client.SendAsync(request);
    }

    private static async Task ShouldBeChallengedAsync(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.WwwAuthenticate.Select(value => value.ToString()).ShouldBe([KcMcpAuthentication.BearerScheme]);
        (await response.Content.ReadAsByteArrayAsync()).ShouldBeEmpty();
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
    }
}
