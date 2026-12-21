// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Enums;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// The configuration part of the start check of the internet mode: every single condition fails on its own, everything in order lets
/// the installation start, and the local mode is never checked. A proxy on the same server is trusted by its unix domain socket only
/// (every listener a socket, no proxy network); loopback is refused, and sockets next to TCP listeners too. Also the rule for the public origin and its normalised form.
/// </summary>
[TestFixture]
public class InternetModeStartupCheckTests
{
    private const string PublicOrigin = "https://auditus.example.org";
    private const string PublicHost = "auditus.example.org";
    private const string ProxyNetwork = "172.30.0.0/24";

    [Test]
    public void A_complete_internet_configuration_has_no_problem()
    {
        InternetModeStartupCheck.FindProblems(Internet(), DeploymentDefaults.LocalAllowedHosts).ShouldBeEmpty();
        InternetModeStartupCheck.FindProblems(Internet(), null).ShouldBeEmpty();
        InternetModeStartupCheck.FindProblems(Internet(), PublicHost).ShouldBeEmpty();
        InternetModeStartupCheck.FindProblems(Internet(), "auditus.example.org").ShouldBeEmpty();
    }

    [Test]
    public void The_local_mode_is_never_checked()
    {
        var local = new DeploymentOptions { Mode = DeploymentMode.Local, PublicOrigin = "http://anything", TrustedProxyNetwork = "x" };

        InternetModeStartupCheck.FindProblems(local, "example.org").ShouldBeEmpty();
        InternetModeStartupCheck.FindProblems(new DeploymentOptions(), null).ShouldBeEmpty();
    }

    [Test]
    public void An_undefined_mode_number_stops_the_start()
    {
        var options = new DeploymentOptions { Mode = (DeploymentMode)7 };

        InternetModeStartupCheck.FindProblems(options, null).ShouldBe([InternetModeStartupCheck.UnknownModeProblem]);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("http://auditus.example.org")]
    [TestCase("https://auditus.example.org/app")]
    [TestCase("https://auditus.example.org/?x=1")]
    [TestCase("https://auditus.example.org/#top")]
    [TestCase("https://user:pw@auditus.example.org")]
    [TestCase("https://5.222.34.170")]
    [TestCase("https://[2a01:4f9::1]")]
    [TestCase("auditus.example.org")]
    [TestCase("ftp://auditus.example.org")]
    [TestCase("https://localhost")]
    [TestCase("https://auditus")]
    [TestCase("https://auditus.localhost")]
    [TestCase("https://auditus.example.org.")]
    public void A_missing_or_wrong_public_origin_stops_the_start(string? origin)
    {
        var options = Internet();
        options.PublicOrigin = origin;

        InternetModeStartupCheck.FindProblems(options, null).ShouldContain(InternetModeStartupCheck.PublicOriginProblem);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("172.30.0.1")]
    [TestCase("not-a-network")]
    [TestCase("172.30.0.0/33")]
    public void A_missing_or_unreadable_proxy_network_stops_the_start(string? network)
    {
        var options = Internet();
        options.TrustedProxyNetwork = network;

        InternetModeStartupCheck.FindProblems(options, null).ShouldBe([InternetModeStartupCheck.TrustedProxyNetworkMissingProblem]);
    }

    [TestCase("0.0.0.0/0")]
    [TestCase("10.0.0.0/8")]
    [TestCase("172.16.0.0/12")]
    [TestCase("::/0")]
    [TestCase("fd00::/8")]
    public void A_proxy_network_wider_than_a_docker_network_stops_the_start(string network)
    {
        var options = Internet();
        options.TrustedProxyNetwork = network;

        InternetModeStartupCheck.FindProblems(options, null).ShouldBe([InternetModeStartupCheck.TrustedProxyNetworkTooWideProblem]);
    }

    [TestCase("172.17.0.0/16")]
    [TestCase("172.30.0.0/24")]
    [TestCase("10.20.0.0/24")]
    [TestCase("192.168.50.0/24")]
    [TestCase("fd12:3456:789a::/64")]
    public void A_private_docker_sized_proxy_network_is_accepted(string network)
    {
        var options = Internet();
        options.TrustedProxyNetwork = network;

        InternetModeStartupCheck.FindProblems(options, null).ShouldBeEmpty();
    }

    [TestCase("127.0.0.0/16")]
    [TestCase("127.0.0.2/32")]
    [TestCase("8.8.8.0/24")]
    [TestCase("172.32.0.0/16")]
    [TestCase("192.169.0.0/24")]
    [TestCase("2001:db8::/64")]
    [TestCase("::/127")]
    public void A_proxy_network_outside_the_private_ranges_stops_the_start(string network)
    {
        var options = Internet();
        options.TrustedProxyNetwork = network;

        InternetModeStartupCheck.FindProblems(options, null).ShouldBe([InternetModeStartupCheck.TrustedProxyNetworkNotPrivateProblem]);
    }

    [TestCase("127.0.0.1/32", "http://127.0.0.1:5080")]
    [TestCase("::1/128", "http://[::1]:5080")]
    [TestCase("127.0.0.1/32", "http://localhost:5080;http://127.0.0.1:5081")]
    [TestCase("127.0.0.1/32", null)]
    [TestCase("::1/128", "http://0.0.0.0:5080")]
    public void A_loopback_proxy_stops_the_start_even_when_the_api_listens_on_this_computer_alone(string network, string? urls)
    {
        var options = Internet();
        options.TrustedProxyNetwork = network;

        InternetModeStartupCheck.FindProblems(options, null, new DeploymentListeners(urls, null, null, []))
            .ShouldBe([InternetModeStartupCheck.LoopbackProxyProblem]);
    }

    [TestCase("http://unix:/run/auditus/api.sock", null)]
    [TestCase("http://unix:/run/auditus/api.sock", "")]
    [TestCase("http://unix:/run/auditus/api.sock;https://unix:/run/auditus/other.sock", "  ")]
    public void A_proxy_on_a_unix_socket_is_accepted_when_every_listener_is_a_socket_and_no_network_is_set(string urls, string? network)
    {
        var options = Internet();
        options.TrustedProxyNetwork = network;
        var listeners = new DeploymentListeners(urls, null, null, []);

        InternetModeStartupCheck.FindProblems(options, null, listeners).ShouldBeEmpty();
        InternetModeStartupCheck.TrustsUnixSocketProxy(network, listeners).ShouldBeTrue();
    }

    [TestCase("172.30.0.0/24")]
    [TestCase("127.0.0.1/32")]
    public void A_proxy_network_next_to_a_unix_socket_stops_the_start(string network)
    {
        var options = Internet();
        options.TrustedProxyNetwork = network;
        var listeners = new DeploymentListeners("http://unix:/run/auditus/api.sock", null, null, []);

        InternetModeStartupCheck.FindProblems(options, null, listeners).ShouldBe([InternetModeStartupCheck.UnixSocketWithProxyNetworkProblem]);
        InternetModeStartupCheck.TrustsUnixSocketProxy(network, listeners).ShouldBeFalse();
    }

    [TestCase("http://unix:/run/auditus/api.sock;http://127.0.0.1:5080", null, null, null)]
    [TestCase("http://unix:/run/auditus/api.sock", "8080", null, null)]
    [TestCase("http://unix:/run/auditus/api.sock", null, "8443", null)]
    [TestCase("http://unix:/run/auditus/api.sock", null, null, "http://127.0.0.1:5081")]
    [TestCase("http://127.0.0.1:5080", null, null, "http://unix:/run/auditus/api.sock")]
    public void A_unix_socket_next_to_a_tcp_listener_stops_the_start(string urls, string? httpPorts, string? httpsPorts, string? endpoint)
    {
        var options = Internet();
        options.TrustedProxyNetwork = null;
        var listeners = new DeploymentListeners(urls, httpPorts, httpsPorts, endpoint is null ? [] : [endpoint]);

        InternetModeStartupCheck.FindProblems(options, null, listeners).ShouldBe([InternetModeStartupCheck.MixedListenersProblem]);
        InternetModeStartupCheck.TrustsUnixSocketProxy(null, listeners).ShouldBeFalse();
    }

    [TestCase("http://127.0.0.1:5080")]
    [TestCase(null)]
    public void Tcp_listeners_without_a_proxy_network_stop_the_start(string? urls)
    {
        var options = Internet();
        options.TrustedProxyNetwork = null;

        InternetModeStartupCheck.FindProblems(options, null, new DeploymentListeners(urls, null, null, []))
            .ShouldBe([InternetModeStartupCheck.TrustedProxyNetworkMissingProblem]);
    }

    [TestCase("http://unix:/run/auditus/api.sock", "/run/auditus/api.sock")]
    [TestCase("https://unix:/run/auditus/api.sock:/base", "/run/auditus/api.sock")]
    [TestCase("http://unix:/", null)]
    [TestCase("http://unix:run/auditus/api.sock", null)]
    [TestCase("http://UNIX:/run/auditus/api.sock", null)]
    [TestCase("http://127.0.0.1:5080", null)]
    [TestCase("unix:/run/auditus/api.sock", null)]
    public void A_unix_socket_url_is_read_the_way_kestrel_reads_it(string url, string? expected)
    {
        DeploymentListeners.UnixSocketPathOf(url).ShouldBe(expected);
        DeploymentListeners.IsUnixSocketUrl(url).ShouldBe(expected is not null);
    }

    [TestCase("*")]
    [TestCase("evil.example")]
    [TestCase("auditus.example.org;evil.example")]
    [TestCase("localhost")]
    public void An_allowed_hosts_value_that_differs_from_the_public_host_stops_the_start(string allowedHosts)
    {
        InternetModeStartupCheck.FindProblems(Internet(), allowedHosts).ShouldBe([InternetModeStartupCheck.AllowedHostsProblem]);
    }

    [Test]
    public void Every_problem_is_named_at_once()
    {
        var options = new DeploymentOptions { Mode = DeploymentMode.Internet };

        InternetModeStartupCheck.FindProblems(options, "*").ShouldBe(
        [
            InternetModeStartupCheck.PublicOriginProblem,
            InternetModeStartupCheck.TrustedProxyNetworkMissingProblem,
            InternetModeStartupCheck.AllowedHostsProblem,
        ]);
    }

    [TestCase("https://auditus.example.org", "https://auditus.example.org")]
    [TestCase("https://auditus.example.org/", "https://auditus.example.org")]
    [TestCase(" https://auditus.example.org ", "https://auditus.example.org")]
    [TestCase("https://auditus.example.org:443", "https://auditus.example.org")]
    [TestCase("https://auditus.example.org:8443", "https://auditus.example.org:8443")]
    public void The_public_origin_is_normalised_as_a_browser_writes_it(string configured, string expected)
    {
        PublicOriginRule.Normalize(configured).ShouldBe(expected);
        PublicOriginRule.HostOf(configured).ShouldBe(PublicHost);
    }

    [Test]
    public void The_setup_code_file_lies_next_to_the_key_ring_folder_unless_configured()
    {
        var keyRing = Path.Combine(Path.GetTempPath(), "auditus-data", "keyring");
        var configured = Path.Combine(Path.GetTempPath(), "elsewhere", "code.txt");

        new DeploymentOptions().ResolveSetupCodePath(keyRing)
            .ShouldBe(Path.Combine(Path.GetTempPath(), "auditus-data", SetupCodeRules.FileName));
        new DeploymentOptions { SetupCodePath = configured }.ResolveSetupCodePath(keyRing).ShouldBe(configured);
    }

    private static DeploymentOptions Internet() => new()
    {
        Mode = DeploymentMode.Internet,
        PublicOrigin = PublicOrigin,
        TrustedProxyNetwork = ProxyNetwork,
    };
}
