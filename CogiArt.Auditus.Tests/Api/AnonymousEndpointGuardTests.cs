// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.RegularExpressions;
using CogiArt.Common.Api.Mcp.Auth;
using CogiArt.Auditus.Api.Presentation.Constants;
using CogiArt.Auditus.Tests.Integration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// Every endpoint needs the owner session unless it is on the short allow-list below. A new anonymous endpoint fails the first test;
/// an endpoint that answers anything but 401 without a session fails the second. <c>api/app-link/sign-in/apps</c> is anonymous for the
/// framework only: the route asks for the session itself and answers 401
/// without one and 403 to a restricted one (<see cref="AppSwitcherRoutesApiTests"/>). The factory runs with a UI build, so the UI fallback
/// (the only anonymous endpoint outside the session routes) and the protected <c>api/{**path}</c> fallback are part of the sweep. The
/// MCP endpoint (exactly one, marked with <see cref="McpEndpointMetadata"/>) is not anonymous but needs its own token instead of
/// the session and answers 404 while MCP is off, so the 401 sweep counts and skips it; <see cref="McpEndpointAuthTests"/> and
/// <see cref="McpApplicationWiringTests"/> cover it. The library's anonymous catch-all on <c>mcp</c> (<c>* mcp</c>) answers every other
/// method with 405 and a POST without JSON with 415 and reaches no data. The vault's device routes need a device token instead of the session; without any
/// credential they answer 401 like every other route, so the sweep covers them unchanged; only the pairing is anonymous.
/// </summary>
[TestFixture]
public partial class AnonymousEndpointGuardTests
{
    private const string AnyMethod = "*";
    private const string RouteValue = "00000000-0000-0000-0000-000000000001";
    private const int McpEndpointCount = 1;

    private static readonly string[] AnonymousAllowList =
    [
        "GET api/session",
        "POST api/session/setup",
        "POST api/session/setup/code",
        "POST api/session/setup/authenticator",
        "POST api/session/setup/passkey/options",
        "POST api/session/login",
        "POST api/session/logout",
        "POST api/session/passkey/options",
        "POST api/session/passkey",
        "POST api/session/pending-changes/cancel",
        "POST api/vault/device/pair",
        "POST api/app-link/exchange",
        "POST api/app-link/sign-in/start",
        "POST api/app-link/sign-in/finish",
        "POST api/app-link/sign-in/fresh/start",
        "POST api/app-link/sign-in/once",
        "GET api/app-link/sign-in/source",
        "GET api/app-link/sign-in/apps",
        "GET health",
        "HEAD health",
        "GET {*path:nonfile}",
        "HEAD {*path:nonfile}",
        "* mcp",
    ];

    private string _uiRoot = null!;
    private AuditusApiFactory _factory = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _uiRoot = Path.Combine(Path.GetTempPath(), $"auditus-guard-ui-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_uiRoot);
        await File.WriteAllTextAsync(Path.Combine(_uiRoot, UiHosting.IndexFile), "<html></html>");
        _factory = new AuditusApiFactory(uiRootPath: _uiRoot);
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _factory.Dispose();
        Directory.Delete(_uiRoot, recursive: true);
    }

    [Test]
    public void Only_the_allow_listed_endpoints_are_anonymous()
    {
        var anonymous = Endpoints()
            .Where(endpoint => endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .SelectMany(Describe)
            .ToList();

        anonymous.ShouldBe(AnonymousAllowList, ignoreOrder: true);
    }

    [Test]
    public async Task Every_other_endpoint_answers_401_without_a_session_and_never_redirects()
    {
        using var client = _factory.CreateGuardedClient(allowAutoRedirect: false);
        var protectedEndpoints = Endpoints().Where(endpoint => endpoint.Metadata.GetMetadata<IAllowAnonymous>() is null).ToList();
        protectedEndpoints.Count(IsMcpEndpoint).ShouldBe(McpEndpointCount);
        protectedEndpoints = protectedEndpoints.Where(endpoint => !IsMcpEndpoint(endpoint)).ToList();
        protectedEndpoints.ShouldNotBeEmpty();

        foreach (var endpoint in protectedEndpoints)
        {
            foreach (var method in Methods(endpoint))
            {
                var httpMethod = method == AnyMethod ? HttpMethod.Get : new HttpMethod(method);
                var path = "/" + RouteParameter().Replace(endpoint.RoutePattern.RawText!.TrimStart('/'), RouteValue);

                var response = await client.SendAsync(new HttpRequestMessage(httpMethod, path));

                response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, $"{method} {path}");
                response.Headers.Location.ShouldBeNull($"{method} {path}");
            }
        }
    }

    private static bool IsMcpEndpoint(RouteEndpoint endpoint) => endpoint.Metadata.GetMetadata<McpEndpointMetadata>() is not null;

    private List<RouteEndpoint> Endpoints() =>
        _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().ToList();

    private static IEnumerable<string> Describe(RouteEndpoint endpoint) =>
        Methods(endpoint).Select(method => $"{method} {endpoint.RoutePattern.RawText!.TrimStart('/')}");

    private static IEnumerable<string> Methods(RouteEndpoint endpoint) =>
        endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods is { Count: > 0 } methods ? methods : [AnyMethod];

    [GeneratedRegex(@"\{[^}]+\}")]
    private static partial Regex RouteParameter();
}
