// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Tests.Integration;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.SignIn;
using CogiArt.Common.Api.Core;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The shared sign-in per way Auditus is installed. The library's switch and its tables belong together, so the switch is on in every
/// installation; an installation in a local network still starts, but has no route of the shared sign-in and no connection to another app.
/// </summary>
[TestFixture]
[NonParallelizable]
public class SignInOnlyHostingApiTests
{
    private const string LanListener = "http://0.0.0.0:5080";
    private const string LanAllowedHosts = "auditus.lan;192.168.1.20;localhost;127.0.0.1";
    private const string LanAddress = "auditus.lan:5080";
    private const string ProxyNetwork = "172.30.0.0/24";

    private static readonly string[] Routes =
    [
        SignInRoutes.Start, SignInRoutes.Finish, SignInRoutes.FreshStart, SignInRoutes.SourceName, SignInRoutes.Once,
        SignInRoutes.OnceNotices, SignInRoutes.OnceNoticeSeen,
    ];

    private string _folder = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _folder = Path.Combine(Path.GetTempPath(), $"auditus-sign-in-only-{Guid.NewGuid():N}");
    }

    [TearDown]
    public async Task TearDown()
    {
        await TestDatabase.RemoveOwnerAsync();
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Test]
    public async Task An_installation_in_a_local_network_starts_without_a_route_of_the_shared_sign_in()
    {
        using var factory = new AuditusApiFactory(settings: new Dictionary<string, string?>
        {
            [DeploymentDefaults.UrlsKey] = LanListener,
            [DeploymentDefaults.AllowedHostsKey] = LanAllowedHosts,
        });
        using var client = factory.CreateGuardedClient();
        client.DefaultRequestHeaders.Host = LanAddress;

        (await client.GetAsync("/api/session")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.GetAsync("/" + SignInRoutes.SourceName)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        SwitchIsOn(factory).ShouldBeTrue();
        MappedRoutes(factory).ShouldBeEmpty();
        await using var context = TestDatabase.CreateContext();
        (await context.Set<AppLinkSource>().CountAsync()).ShouldBe(0);
    }

    [Test]
    public void The_owner_s_computer_has_the_routes()
    {
        using var factory = new AuditusApiFactory();

        SwitchIsOn(factory).ShouldBeTrue();
        MappedRoutes(factory).ShouldBe(Routes, ignoreOrder: true);
    }

    [Test]
    public void A_server_has_the_routes()
    {
        using var factory = new AuditusApiFactory(
            settings: InternetModeApiTests.InternetSettings(Path.Combine(_folder, SetupCodeRules.FileName), ProxyNetwork));

        SwitchIsOn(factory).ShouldBeTrue();
        MappedRoutes(factory).ShouldBe(Routes, ignoreOrder: true);
    }

    private static bool SwitchIsOn(AuditusApiFactory factory) =>
        factory.Services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.AppLink.SignInOnlyEnabled;

    private static List<string> MappedRoutes(AuditusApiFactory factory) =>
        factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Select(endpoint => endpoint.RoutePattern.RawText!.TrimStart('/'))
            .Where(route => Routes.Contains(route, StringComparer.Ordinal))
            .ToList();
}
