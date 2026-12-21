// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text;
using CogiArt.Common.Api.Mcp;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Presentation.Constants;
using CogiArt.Auditus.Api.Presentation.Mcp;
using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The rows of the MCP status matrix around the gate, on the whole application (<see cref="McpPipelineTestHost"/>): the request guard
/// refuses cross-site, a foreign origin and every MCP-looking path except the exact <c>/mcp</c> without the custom header; Auditus' gate
/// (<see cref="McpGateMiddleware"/>) answers 404 while MCP is off or forbidden by the configuration; the library answers 405 with
/// <c>Allow: POST</c> for any other method (never the UI), 401 without a valid token and, only after a successful sign-in, 413 for a
/// body over 64 KB by length or chunked; every answer is empty and carries <c>Cache-Control: no-store</c>.
/// </summary>
[TestFixture]
public class McpGateTests
{
    private const string Path = "/mcp";
    private const string ForeignOrigin = "https://evil.example";
    private const string AllowedOrigin = "https://tool.example";
    private const string SmallBody = "{}";
    private const string UiMarker = "<html>ui fallback</html>";
    private const string IndexFile = "index.html";

    private string _uiRoot = null!;
    private McpPipelineTestHost _host = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        _uiRoot = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"auditus-mcp-gate-ui-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_uiRoot);
        await File.WriteAllTextAsync(System.IO.Path.Combine(_uiRoot, IndexFile), UiMarker);
        _host = await McpPipelineTestHost.StartAsync(allowedOrigins: [AllowedOrigin], uiRootPath: _uiRoot);
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
    {
        await _host.DisposeAsync();
        Directory.Delete(_uiRoot, recursive: true);
    }

    [SetUp]
    public async Task SetUp() => await _host.ResetAsync();

    [TestCase("POST")]
    [TestCase("GET")]
    [TestCase("HEAD")]
    [TestCase("DELETE")]
    [TestCase("OPTIONS")]
    public async Task While_the_switch_is_off_every_method_is_404_with_an_empty_body_and_no_store(string method)
    {
        var response = await SendAsync(new HttpMethod(method), Path);

        await ShouldBeEmptyAsync(response, HttpStatusCode.NotFound);
    }

    [Test]
    public async Task While_the_switch_is_off_a_valid_masked_or_unmasked_token_is_404_too()
    {
        var masked = (await _host.Tokens.AddAsync(_host.NowUtc)).PlainKey;
        var unmasked = (await _host.Tokens.AddAsync(_host.NowUtc, McpScopes.Unmasked)).PlainKey;

        foreach (var plainKey in new[] { masked, unmasked })
        {
            await ShouldBeEmptyAsync(await SendAsync(HttpMethod.Post, Path, plainKey: plainKey), HttpStatusCode.NotFound);
        }
    }

    [TestCase("/MCP")]
    [TestCase("/mcp/")]
    public async Task While_the_switch_is_off_a_routed_variant_with_the_guard_header_is_404(string path)
    {
        var response = await SendAsync(HttpMethod.Post, path, guarded: true);

        await ShouldBeEmptyAsync(response, HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Forbidden_by_the_configuration_is_404_even_with_the_switch_on()
    {
        await using var host = await McpPipelineTestHost.StartAsync(allowedByConfiguration: false);
        host.Settings.Enabled = true;
        var (plainKey, _) = await host.Tokens.AddAsync(host.NowUtc);
        using var request = new HttpRequestMessage(HttpMethod.Post, Path) { Content = McpPipelineTestHost.JsonBody() };
        request.Headers.Add(HeaderNames.Authorization, $"Bearer {plainKey}");

        var response = await host.Client.SendAsync(request);

        await ShouldBeEmptyAsync(response, HttpStatusCode.NotFound);
    }

    [TestCase("GET")]
    [TestCase("HEAD")]
    [TestCase("DELETE")]
    [TestCase("OPTIONS")]
    public async Task With_the_switch_on_any_method_but_post_is_405_with_allow_post_and_never_the_ui(string method)
    {
        _host.Settings.Enabled = true;

        var response = await SendAsync(new HttpMethod(method), Path);

        await ShouldBeEmptyAsync(response, HttpStatusCode.MethodNotAllowed);
        response.Content.Headers.Allow.ShouldBe([HttpMethods.Post]);
    }

    [Test]
    public async Task The_ui_fallback_still_answers_other_paths_so_the_405_comes_from_the_mcp_route()
    {
        var response = await _host.Client.GetAsync("/notes/today");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldBe(UiMarker);
    }

    [Test]
    public async Task A_body_over_the_limit_by_its_length_is_413_after_the_sign_in()
    {
        _host.Settings.Enabled = true;
        var plainKey = await NewKeyAsync();

        var response = await SendAsync(
            HttpMethod.Post, Path, content: new ByteArrayContent(new byte[KcMcpOptions.DefaultMaxRequestBodyBytes + 1]), plainKey: plainKey);

        await ShouldBeEmptyAsync(response, HttpStatusCode.RequestEntityTooLarge);
    }

    [Test]
    public async Task A_body_over_the_limit_without_a_valid_token_meets_the_sign_in_first()
    {
        _host.Settings.Enabled = true;

        var response = await SendAsync(HttpMethod.Post, Path, content: new ByteArrayContent(new byte[KcMcpOptions.DefaultMaxRequestBodyBytes + 1]));

        await ShouldBeEmptyAsync(response, HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_chunked_body_over_the_limit_is_413_after_the_sign_in()
    {
        _host.Settings.Enabled = true;
        var plainKey = await NewKeyAsync();

        var response = await SendAsync(
            HttpMethod.Post, Path, content: new ChunkedByteContent(new byte[KcMcpOptions.DefaultMaxRequestBodyBytes + 1]), plainKey: plainKey);

        await ShouldBeEmptyAsync(response, HttpStatusCode.RequestEntityTooLarge);
    }

    [Test]
    public async Task A_chunked_body_within_the_limit_passes_the_gate_and_meets_the_sign_in()
    {
        _host.Settings.Enabled = true;

        var response = await SendAsync(HttpMethod.Post, Path, content: new ChunkedByteContent(Encoding.UTF8.GetBytes(SmallBody)));

        await ShouldBeEmptyAsync(response, HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_body_of_exactly_the_limit_passes_the_gate()
    {
        _host.Settings.Enabled = true;
        var plainKey = await NewKeyAsync();

        var withoutToken = await SendAsync(HttpMethod.Post, Path, content: new ByteArrayContent(new byte[KcMcpOptions.DefaultMaxRequestBodyBytes]));
        var withToken = await SendAsync(
            HttpMethod.Post, Path, content: new ByteArrayContent(new byte[KcMcpOptions.DefaultMaxRequestBodyBytes]), plainKey: plainKey);

        withoutToken.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        withToken.StatusCode.ShouldNotBe(HttpStatusCode.RequestEntityTooLarge);
        withToken.StatusCode.ShouldNotBe(HttpStatusCode.Unauthorized);
    }

    [TestCase("POST")]
    [TestCase("DELETE")]
    public async Task The_exact_path_needs_no_guard_header(string method)
    {
        _host.Settings.Enabled = true;

        var response = await SendAsync(new HttpMethod(method), Path);

        response.StatusCode.ShouldNotBe(HttpStatusCode.Forbidden);
    }

    [TestCase("/mcp/")]
    [TestCase("//mcp")]
    [TestCase("/mcp/x")]
    [TestCase("/MCP")]
    public async Task Every_other_mcp_looking_path_without_the_guard_header_is_403(string path)
    {
        _host.Settings.Enabled = true;

        var response = await SendAsync(HttpMethod.Post, path);

        await ShouldBeEmptyAsync(response, HttpStatusCode.Forbidden, expectNoStore: false);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task A_cross_site_post_is_403_whether_the_switch_is_on_or_off(bool enabled)
    {
        _host.Settings.Enabled = enabled;
        using var request = new HttpRequestMessage(HttpMethod.Post, Path);
        request.Headers.Add(RequestGuardHeaders.FetchSiteHeaderName, RequestGuardHeaders.CrossSiteValue);

        var response = await _host.Client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task A_foreign_origin_is_403_whether_the_switch_is_on_or_off(bool enabled)
    {
        _host.Settings.Enabled = enabled;

        var response = await SendAsync(HttpMethod.Post, Path, origin: ForeignOrigin);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task An_allowed_origin_passes_to_the_sign_in()
    {
        _host.Settings.Enabled = true;

        var response = await SendAsync(HttpMethod.Post, Path, origin: AllowedOrigin);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task An_allowed_origin_with_a_valid_token_reaches_the_sdk()
    {
        _host.Settings.Enabled = true;

        var response = await SendAsync(HttpMethod.Post, Path, origin: AllowedOrigin, plainKey: await NewKeyAsync());

        response.StatusCode.ShouldNotBe(HttpStatusCode.Unauthorized);
        response.StatusCode.ShouldNotBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Two_origin_values_are_403()
    {
        _host.Settings.Enabled = true;
        using var request = new HttpRequestMessage(HttpMethod.Post, Path);
        request.Headers.TryAddWithoutValidation(HeaderNames.Origin, [AllowedOrigin, AllowedOrigin]);

        var response = await _host.Client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [TestCase("/MCP")]
    [TestCase("/mcp/")]
    public async Task A_routed_variant_with_the_guard_header_and_a_foreign_origin_is_403_at_the_gate(string path)
    {
        _host.Settings.Enabled = true;

        var response = await SendAsync(HttpMethod.Post, path, guarded: true, origin: ForeignOrigin);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [TestCase("/MCP")]
    [TestCase("/mcp/")]
    public async Task A_routed_variant_with_the_guard_header_meets_the_sign_in_like_the_exact_path(string path)
    {
        _host.Settings.Enabled = true;

        var response = await SendAsync(HttpMethod.Post, path, guarded: true);

        await ShouldBeEmptyAsync(response, HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_double_slash_path_with_the_guard_header_is_no_mcp_route_and_meets_the_owner_session()
    {
        _host.Settings.Enabled = true;
        var plainKey = await NewKeyAsync();

        var withoutToken = await SendAsync(HttpMethod.Post, "//mcp", guarded: true);
        var withToken = await SendAsync(HttpMethod.Post, "//mcp", guarded: true, plainKey: plainKey);

        foreach (var response in new[] { withoutToken, withToken })
        {
            await ShouldBeEmptyAsync(response, HttpStatusCode.Unauthorized);
            response.Headers.WwwAuthenticate.ShouldBeEmpty();
        }
    }

    private async Task<string> NewKeyAsync() => (await _host.Tokens.AddAsync(_host.NowUtc)).PlainKey;

    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method, string path, bool guarded = false, string? origin = null, HttpContent? content = null, string? plainKey = null)
    {
        var address = new Uri(_host.BaseAddress.GetLeftPart(UriPartial.Authority) + path);
        using var request = new HttpRequestMessage(method, address) { Content = content ?? (method == HttpMethod.Post ? McpPipelineTestHost.JsonBody() : null) };
        if (request.Content is not null && request.Content.Headers.ContentType is null)
        {
            request.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(McpPipelineTestHost.JsonMediaType);
        }

        if (guarded)
        {
            request.Headers.Add(RequestGuardHeaders.RequiredHeaderName, RequestGuardHeaders.RequiredHeaderValue);
        }

        if (origin is not null)
        {
            request.Headers.Add(HeaderNames.Origin, origin);
        }

        if (plainKey is not null)
        {
            request.Headers.TryAddWithoutValidation(HeaderNames.Authorization, $"Bearer {plainKey}");
        }

        return await _host.Client.SendAsync(request);
    }

    private static async Task ShouldBeEmptyAsync(HttpResponseMessage response, HttpStatusCode status, bool expectNoStore = true)
    {
        response.StatusCode.ShouldBe(status);
        (await response.Content.ReadAsByteArrayAsync()).ShouldBeEmpty();
        if (expectNoStore)
        {
            response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
        }
    }
}
