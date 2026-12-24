// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Common.Api.Hosting;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Presentation.Constants;
using CogiArt.Auditus.Api.Presentation.Hosting;
using CogiArt.Auditus.Api.Presentation.Mcp;
using CogiArt.Auditus.Tests.Architecture;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// How <see cref="AuditusHostingProfile"/> derives the library's hosting options from the configuration Auditus already has: the
/// internet mode (native server on unix sockets and company server) always runs the library's server mode with Auditus' own policies,
/// everything else the local mode with host filter and Origin rule; a local network is
/// recognised by its listener or by a name in <c>AllowedHosts</c>, names the filter cannot take stop the start only there, and the UI's
/// development server may write only in the Development environment, on the origin <c>angular.json</c> serves it on.
/// </summary>
[TestFixture]
public class AuditusHostingProfileTests
{
    private const string PublicOrigin = "https://auditus.example.ch";
    private const string PublicHost = "auditus.example.ch";
    private const string SocketUrl = "http://unix:/run/auditus/api.sock";
    private const string ProxyNetwork = "172.30.0.0/24";
    private const string ContainerUrl = "http://172.30.0.5:8080";
    private const string LoopbackUrl = "http://127.0.0.1:5080";
    private const string LocalAllowedHosts = "localhost;127.0.0.1";
    private const string LanUrl = "http://0.0.0.0:5080";
    private const string LanAllowedHosts = "auditus.lan;localhost;127.0.0.1";
    private const string LanHost = "auditus.lan";
    private const string WildcardAllowedHosts = "*";
    private const string HttpPort = "5080";
    private const string KeyRingFolder = "/var/lib/auditus/keyring";
    private const string AngularFile = "angular.json";
    private const string HttpScheme = "http://";
    private const char PortSeparator = ':';

    [TestCase(null, SocketUrl, AuditusHostingSetup.NativeServer)]
    [TestCase(ProxyNetwork, ContainerUrl, AuditusHostingSetup.CompanyServer)]
    public void The_internet_mode_always_yields_the_server_mode_with_the_installation_s_values(
        string? proxyNetwork, string url, AuditusHostingSetup setup)
    {
        var profile = AuditusHostingProfile.From(Internet(proxyNetwork), null, Listeners(url), isDevelopment: false, KeyRingFolder);
        var hosting = new KcHostingOptions();

        profile.Apply(hosting);

        profile.Setup.ShouldBe(setup);
        hosting.Mode.ShouldBe(KcHostingMode.Server);
        hosting.PublicOrigin.ShouldBe(PublicOrigin);
        hosting.KeyRingPath.ShouldBe(KeyRingFolder);
        hosting.TrustedProxyNetwork.ShouldBe(proxyNetwork);
        hosting.UnixSocketPath.ShouldBeNull();
        hosting.ContentSecurityPolicy.ShouldBe(SecurityHeaderValues.ContentSecurityPolicy);
        hosting.PermissionsPolicy.ShouldBe(SecurityHeaderValues.PermissionsPolicy);
        hosting.AllowedOrigins.ShouldBe(AuditusHostingProfile.ExtensionOrigins);
        hosting.AllowedCookieOrigins.ShouldBeEmpty();
        hosting.OriginRuleCookieNames.ShouldBe(AuditusHostingProfile.AppCookieNames);
        hosting.OriginRuleExemptPaths.ShouldBe([McpRoutes.Pattern]);
        hosting.AllowLanAccess.ShouldBeFalse();
        hosting.LanHosts.ShouldBeEmpty();
    }

    [Test]
    public void The_owner_s_computer_gets_the_library_defaults_without_lan_access()
    {
        var hosting = new KcHostingOptions();

        var profile = Profile(new DeploymentOptions(), LocalAllowedHosts, Listeners(LoopbackUrl));
        profile.Apply(hosting);

        profile.Setup.ShouldBe(AuditusHostingSetup.LocalComputer);
        profile.Problems.ShouldBeEmpty();
        hosting.LocalHostFilteringEnabled.ShouldBeTrue();
        hosting.LocalOriginRuleEnabled.ShouldBeTrue();
        hosting.AllowLanAccess.ShouldBeFalse();
        hosting.AllowedCookieOrigins.ShouldBeEmpty();
    }

    [Test]
    public void A_wildcard_in_allowed_hosts_on_this_computer_alone_is_narrowed_to_its_names_without_stopping_the_start()
    {
        var profile = Profile(new DeploymentOptions(), WildcardAllowedHosts, Listeners(LoopbackUrl));

        profile.Setup.ShouldBe(AuditusHostingSetup.LocalComputer);
        profile.Problems.ShouldBeEmpty();
    }

    [Test]
    public void A_listener_beyond_this_computer_makes_a_local_network_with_the_names_of_allowed_hosts()
    {
        var profile = Profile(new DeploymentOptions(), LanAllowedHosts, Listeners(LanUrl));

        profile.Setup.ShouldBe(AuditusHostingSetup.LocalNetwork);
        profile.LanHosts.ShouldBe([LanHost]);
        profile.Problems.ShouldBeEmpty();
    }

    [Test]
    public void A_port_setting_listens_on_every_interface_and_makes_a_local_network()
    {
        var profile = Profile(new DeploymentOptions(), LocalAllowedHosts, new DeploymentListeners(null, HttpPort, null, []));

        profile.Setup.ShouldBe(AuditusHostingSetup.LocalNetwork);
        profile.LanHosts.ShouldBeEmpty();
    }

    [Test]
    public void A_lan_name_in_allowed_hosts_makes_a_local_network_on_a_loopback_listener_too()
    {
        var profile = Profile(new DeploymentOptions(), LanAllowedHosts, Listeners(LoopbackUrl));

        profile.Setup.ShouldBe(AuditusHostingSetup.LocalNetwork);
        profile.LanHosts.ShouldBe([LanHost]);
    }

    [Test]
    public void A_wildcard_in_allowed_hosts_on_a_local_network_stops_the_start()
    {
        var profile = Profile(new DeploymentOptions(), WildcardAllowedHosts, Listeners(LanUrl));

        profile.Problems.ShouldBe([AuditusHostingProfile.LanAllowedHostsProblem]);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Only_the_development_environment_lets_the_ui_development_server_write_with_the_session_cookie(bool isDevelopment)
    {
        var profile = AuditusHostingProfile.From(new DeploymentOptions(), LocalAllowedHosts, Listeners(LoopbackUrl), isDevelopment);

        profile.CookieOrigins.Contains(AuditusHostingProfile.DevelopmentUiOrigin).ShouldBe(isDevelopment);
    }

    [Test]
    public void A_server_never_lets_the_ui_development_server_write()
    {
        var profile = AuditusHostingProfile.From(Internet(ProxyNetwork), null, Listeners(ContainerUrl), isDevelopment: true);

        profile.CookieOrigins.ShouldBeEmpty();
    }

    [Test]
    public void The_development_origin_is_the_one_angular_json_serves_the_ui_on()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryPaths.UiRoot(), AngularFile)));
        var serve = document.RootElement.GetProperty("projects").EnumerateObject().Single().Value
            .GetProperty("architect").GetProperty("serve").GetProperty("options");

        var origin = HttpScheme + serve.GetProperty("host").GetString() + PortSeparator + serve.GetProperty("port").GetInt32();

        origin.ShouldBe(AuditusHostingProfile.DevelopmentUiOrigin);
    }

    private static AuditusHostingProfile Profile(DeploymentOptions options, string? allowedHosts, DeploymentListeners listeners) =>
        AuditusHostingProfile.From(options, allowedHosts, listeners, isDevelopment: false);

    private static DeploymentOptions Internet(string? proxyNetwork) => new()
    {
        Mode = DeploymentMode.Internet,
        PublicOrigin = PublicOrigin,
        TrustedProxyNetwork = proxyNetwork,
    };

    private static DeploymentListeners Listeners(string url) => new(url, null, null, []);
}
