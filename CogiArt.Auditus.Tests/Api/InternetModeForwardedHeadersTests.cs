// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Presentation.Hosting;
using CogiArt.Auditus.Tests.Integration;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.HostFiltering;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.HttpsPolicy;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The forwarded headers of the internet mode, which the library's server mode applies, seen through the composed application. On real
/// Kestrel the caller is 127.0.0.1, which is never in a (private) proxy network: <c>X-Forwarded-Proto: https</c> is not believed, so no
/// HSTS is sent (HSTS goes on https answers only). With a given direct caller address <c>X-Forwarded-For</c> and <c>X-Forwarded-Proto</c>
/// count only for a caller in the network (also written as an IPv4-mapped IPv6 address), only one hop deep and only once. On the unix
/// domain socket (the connection without an IP address) the proxy's headers count, also once.
/// Also what the setup configures: exactly the public host and no empty host, HSTS for one year with subdomains and no preload, and no
/// forwarded headers of the application itself.
/// </summary>
[TestFixture]
public class InternetModeForwardedHeadersTests
{
    private const string PublicOrigin = "https://auditus.example.org";
    private const string PublicHost = "auditus.example.org";
    private const string ForeignProxyNetwork = "10.20.0.0/16";
    private const string DockerProxyNetwork = "172.30.0.0/24";
    private const string ProxyAddress = "172.30.0.5";
    private const string MappedProxyAddress = "::ffff:172.30.0.5";
    private const string Http = "http";
    private const string OutsideAddress = "198.51.100.7";
    private const string ClientAddress = "203.0.113.9";
    private const string SpoofedAddress = "192.0.2.44";
    private const string HostHeader = "Host";
    private const string ForwardedProtoHeader = "X-Forwarded-Proto";
    private const string ForwardedForHeader = "X-Forwarded-For";
    private const string Https = "https";
    private const string ModeKey = "Auditus:Deployment:Mode";
    private const string PublicOriginKey = "Auditus:Deployment:PublicOrigin";
    private const string ProxyNetworkKey = "Auditus:Deployment:TrustedProxyNetwork";
    private const string InternetMode = "Internet";
    private const int HstsDays = 365;
    private const string StatePath = "/api/session";
    private const string Loopback = "127.0.0.1";

    private string _folder = null!;

    [SetUp]
    public void SetUp() => _folder = Path.Combine(Path.GetTempPath(), $"auditus-forwarded-{Guid.NewGuid():N}");

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Test]
    public async Task The_forwarded_scheme_from_a_caller_outside_the_network_is_not_believed_on_kestrel()
    {
        const string network = ForeignProxyNetwork;
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        using var factory = AuditusApiFactory.StartOnKestrel(
            settings: InternetModeApiTests.InternetSettings(Path.Combine(_folder, SetupCodeRules.FileName), network));
        var port = new Uri(factory.KestrelAddresses.Single()).Port;
        var headers = new Dictionary<string, string> { [HostHeader] = PublicHost, [ForwardedProtoHeader] = Https };

        var response = await RawHttpClient.SendAsync(port, "GET", "/api/session", headers);

        response.Status.ShouldBe((int)HttpStatusCode.OK);
        response.Headers.ContainsKey(HeaderNames.StrictTransportSecurity).ShouldBeFalse();
    }

    [Test]
    public async Task The_public_host_alone_is_allowed_on_kestrel()
    {
        await TestDatabase.ResetAsync();
        using var factory = AuditusApiFactory.StartOnKestrel(
            settings: InternetModeApiTests.InternetSettings(Path.Combine(_folder, SetupCodeRules.FileName), DockerProxyNetwork));
        var port = new Uri(factory.KestrelAddresses.Single()).Port;

        (await RawHttpClient.SendAsync(port, "GET", "/api/session")).Status.ShouldBe((int)HttpStatusCode.BadRequest);
        (await RawHttpClient.SendAsync(port, "GET", "/api/session", new Dictionary<string, string> { [HostHeader] = PublicHost }))
            .Status.ShouldBe((int)HttpStatusCode.OK);
    }

    [TestCase(ProxyAddress, ClientAddress, ClientAddress, Https)]
    [TestCase(MappedProxyAddress, ClientAddress, ClientAddress, Https)]
    [TestCase(OutsideAddress, ClientAddress, OutsideAddress, Http)]
    [TestCase(ProxyAddress, SpoofedAddress + ", " + ClientAddress, ClientAddress, Https)]
    [TestCase(ProxyAddress, SpoofedAddress + ", " + ProxyAddress, ProxyAddress, Https)]
    public async Task Address_and_scheme_come_from_the_trusted_proxy_only_one_hop_deep_and_only_once(
        string caller, string forwardedFor, string expectedAddress, string expectedScheme)
    {
        var recording = new RequestRecordingStartupFilter();
        using var factory = new AuditusApiFactory(
            services =>
            {
                PeerAddressStartupFilter.AddFirst(services, IPAddress.Parse(caller));
                services.AddSingleton<IStartupFilter>(recording);
            },
            settings: InternetModeApiTests.InternetSettings(Path.Combine(_folder, SetupCodeRules.FileName), DockerProxyNetwork));
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri(Http + "://" + PublicHost) });
        using var request = new HttpRequestMessage(HttpMethod.Get, StatePath);
        request.Headers.Add(ForwardedForHeader, forwardedFor);
        request.Headers.Add(ForwardedProtoHeader, Https);

        (await client.SendAsync(request)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var seen = recording.Seen.ShouldHaveSingleItem();
        seen.Client.ShouldBe(IPAddress.Parse(expectedAddress));
        seen.Scheme.ShouldBe(expectedScheme);
    }

    [Test]
    public async Task On_the_unix_socket_the_proxy_s_forwarded_headers_count_once()
    {
        var recording = new RequestRecordingStartupFilter();
        var socket = UnixSocketHttp.SocketPathIn(_folder);
        using var factory = AuditusApiFactory.StartOnUnixSocket(
            socket,
            InternetModeApiTests.InternetSettings(Path.Combine(_folder, SetupCodeRules.FileName), null),
            services => services.AddSingleton<IStartupFilter>(recording));
        using var client = UnixSocketHttp.Client(socket, PublicHost);
        using var request = new HttpRequestMessage(HttpMethod.Get, StatePath);
        request.Headers.Add(ForwardedForHeader, SpoofedAddress + ", " + Loopback);
        request.Headers.Add(ForwardedProtoHeader, Https);

        (await client.SendAsync(request)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var seen = recording.Seen.ShouldHaveSingleItem();
        seen.Client.ShouldBe(IPAddress.Parse(Loopback));
        seen.Scheme.ShouldBe(Https);
    }

    [Test]
    public async Task The_setup_allows_exactly_the_public_host_and_sends_hsts_for_a_year_without_preload()
    {
        await using var app = BuildInternetApp();

        var filtering = app.Services.GetRequiredService<IOptions<HostFilteringOptions>>().Value;
        filtering.AllowedHosts.ShouldBe([PublicHost]);
        filtering.AllowEmptyHosts.ShouldBeFalse();
        app.Services.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value.ForwardedHeaders.ShouldBe(ForwardedHeaders.None);
        var hsts = app.Services.GetRequiredService<IOptions<HstsOptions>>().Value;
        hsts.MaxAge.ShouldBe(TimeSpan.FromDays(HstsDays));
        hsts.IncludeSubDomains.ShouldBeTrue();
        hsts.Preload.ShouldBeFalse();
    }

    private static WebApplication BuildInternetApp()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration[ModeKey] = InternetMode;
        builder.Configuration[PublicOriginKey] = PublicOrigin;
        builder.Configuration[ProxyNetworkKey] = DockerProxyNetwork;
        builder.AddAuditusDeployment();
        return builder.Build();
    }
}
