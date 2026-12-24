// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Headers;
using System.Net.Mime;
using System.Text.Json;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using McpServerAccess = CogiArt.Common.Api.Mcp.McpServerAccess;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Presentation.Constants;
using CogiArt.Auditus.Api.Presentation.Hosting;
using CogiArt.Auditus.Api.Presentation.Mcp;
using CogiArt.Auditus.Tests.Integration;
using Microsoft.AspNetCore.HostFiltering;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The hosting area of the CogiArt.Common library on the composed application host, once per way Auditus is installed. The owner's
/// computer (local mode on 127.0.0.1, also as the Windows installation sets it up), a local network (local mode on every interface with
/// the LAN names of <c>AllowedHosts</c>) run the library's host filter and Origin rule in front of Auditus' own rules, the company
/// server (internet mode, the proxy over a private network, a listener on the container address) the server mode's: legitimate reads and writes pass
/// (the own page with the session cookie, the browser extension with its device token and its own origin, <c>localhost</c> next to
/// <c>127.0.0.1</c>), hostile ones are refused (a foreign or rebound host name 400, a cookie-signed write from a foreign origin 403, an
/// extension origin that carries the session cookie 403). Requests an Auditus rule refuses anyway are not used as proof in the local
/// mode; each refusal that only the library makes there has a control with that step switched off. Both server setups run the library's
/// server mode: the native server behind Caddy on the unix socket (public host and writes, browser extensions, Permissions-Policy once
/// with the microphone, a session cookie that survives a restart, no start with a TCP listener beside the socket) and the company
/// server. Every on/off switch and enum of the library's hosting options is listed as reviewed,
/// so a later pin that adds one fails here until it is looked at.
/// </summary>
[TestFixture]
[NonParallelizable]
public class CogiArtCommonHostingAdoptionTests
{
    private const string PublicOrigin = "https://auditus.example.org";
    private const string PublicHost = "auditus.example.org";
    private const string PlainPublicOrigin = "http://auditus.example.org";
    private const string PlainLocalhostOrigin = "http://localhost";
    private const string CompanyProxyNetwork = "10.213.0.66/32";
    private const string CompanyListener = "http://10.213.0.67:8080";
    private const string CompanySpeechUrl = "http://auditus-stt:8000/";
    private const string CompanySpeechHost = "auditus-stt";
    private const string SpeechKey = "hosting-speech-key-marker-3f81";
    private const string OfficeListener = "http://127.0.0.1:5080";
    private const string OfficeAddress = "127.0.0.1:5080";
    private const string OfficeOrigin = "http://127.0.0.1:5080";
    private const string LocalhostAddress = "localhost:5080";
    private const string LocalhostOrigin = "http://localhost:5080";
    private const string LanListener = "http://0.0.0.0:5080";
    private const string LanHost = "auditus.lan";
    private const string LanAddress = "192.168.1.20";
    private const string LanAllowedHosts = "auditus.lan;192.168.1.20;localhost;127.0.0.1";
    private const string LanNameAddress = "auditus.lan:5080";
    private const string LanIpAddress = "192.168.1.20:5080";
    private const string LanOrigin = "http://auditus.lan:5080";
    private const string LanCleanupUrl = "http://192.168.1.20:8081/";
    private const string AttackerHost = "attacker.example";
    private const string AttackerOrigin = "https://attacker.example";
    private const string RebindingAddress = "attacker.example:5080";
    private const string ChromeExtensionOrigin = "chrome-extension://abcdefghijklmnopabcdefghijklmnop";
    private const string FirefoxExtensionOrigin = "moz-extension://4b1f2c3d-5e6f-4a7b-8c9d-0e1f2a3b4c5d";
    private const string DeviceEntriesPath = "/api/vault/device/entries";
    private const string DeviceToken = "not-a-device-token";
    private const string ForgedSessionId = "forged-session-id";
    private const string EmptyJson = "{}";
    private const string StatePath = "/api/session";
    private const string LoginPath = "/api/session/login";
    private const string LogoutPath = "/api/session/logout";
    private const string SetupCodeRequiredProperty = "setupCodeRequired";
    private const string Bearer = "Bearer";
    private const string ForwardedProtoHeader = "X-Forwarded-Proto";
    private const string Https = "https";
    private const string KeyRingFolderName = "keyring";
    private const string FirstRunFolderName = "first";
    private const string SecondRunFolderName = "second";
    private const string SessionStateProperty = "state";
    private const string SignedInState = "SignedIn";
    private const string SpeechApiKeySetting = "Auditus:Speech:ApiKey";
    private const string InternalServiceHostSetting = "Auditus:Speech:InternalServiceHost";
    private const string RequireSetupCodeSetting = "Auditus:Deployment:RequireSetupCode";
    private const string SetupCodePathSetting = "Auditus:Deployment:SetupCodePath";
    private const string WildcardAllowedHosts = "*";
    private const string AllowedHostsWithPort = "auditus.lan:5080;localhost;127.0.0.1";

    private string _folder = null!;
    private string _codeFile = null!;
    private AuditusApiFactory? _factory;

    private static readonly string[] ReviewedHostingSwitches =
    [
        nameof(KcHostingOptions.Mode),
        nameof(KcHostingOptions.AllowTauriOrigins),
        nameof(KcHostingOptions.AllowLanAccess),
        nameof(KcHostingOptions.LocalOriginRuleEnabled),
        nameof(KcHostingOptions.LocalHostFilteringEnabled),
        nameof(KcHostingOptions.HstsIncludeSubDomains),
        nameof(KcHostingOptions.HstsPreload),
        nameof(KcHostingOptions.ExplicitOwnOriginsOnly),
        nameof(KcHostingOptions.OmitLoopbackHosts),
        nameof(KcHostingOptions.WarnOnWildcardAllowedHosts),
    ];

    public enum LocalStep
    {
        HostFilter,
        OriginRule,
    }

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _folder = Path.Combine(Path.GetTempPath(), $"auditus-hosting-{Guid.NewGuid():N}");
        _codeFile = Path.Combine(_folder, SetupCodeRules.FileName);
    }

    [TearDown]
    public async Task TearDown()
    {
        _factory?.Dispose();
        _factory = null;
        await TestDatabase.RemoveOwnerAsync();
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Test]
    public void Every_switch_of_the_library_hosting_options_was_reviewed_for_this_pin()
    {
        var switches = typeof(KcHostingOptions).GetProperties()
            .Where(property => property.CanWrite && (property.PropertyType == typeof(bool) || property.PropertyType.IsEnum))
            .Select(property => property.Name)
            .Order(StringComparer.Ordinal);

        switches.ShouldBe(ReviewedHostingSwitches.Order(StringComparer.Ordinal));
    }

    [Test]
    public void The_native_server_runs_the_library_server_mode_with_auditus_policies()
    {
        var socket = UnixSocketHttp.SocketPathIn(_folder);
        _factory = AuditusApiFactory.StartOnUnixSocket(socket, NativeServerSettings());

        var options = LibraryOptions();

        AssertServerMode(options.Hosting);
        options.Hosting.TrustedProxyNetwork.ShouldBeNull();
        options.Mcp.Enabled.ShouldBeTrue();
        options.Mcp.ServerAccess.ShouldBe(McpServerAccess.Closed);
        options.Llm.Enabled.ShouldBeFalse();
        _factory.Services.GetRequiredService<IOptions<HostFilteringOptions>>().Value.AllowedHosts.ShouldBe([PublicHost]);
    }

    [Test]
    public async Task The_native_server_behind_caddy_on_the_unix_socket_serves_the_public_host_and_its_writes()
    {
        var socket = UnixSocketHttp.SocketPathIn(_folder);
        _factory = AuditusApiFactory.StartOnUnixSocket(socket, NativeServerSettings());
        using var client = UnixSocketHttp.Client(socket, PublicHost);

        var state = await client.SendAsync(ProxiedRequest(HttpMethod.Get, StatePath));
        var login = await client.SendAsync(ProxiedRequest(HttpMethod.Post, LoginPath, PublicOrigin));

        state.StatusCode.ShouldBe(HttpStatusCode.OK);
        state.Headers.Contains(HeaderNames.StrictTransportSecurity).ShouldBeTrue();
        login.StatusCode.ShouldNotBe(HttpStatusCode.Forbidden);
        login.StatusCode.ShouldNotBe(HttpStatusCode.BadRequest);
        var speech = LibraryOptions().Speech;
        speech.ApiKey.ShouldBe(SpeechKey);
        speech.InstallKey.ShouldBe(SpeechKey);
    }

    [TestCase(ChromeExtensionOrigin)]
    [TestCase(FirefoxExtensionOrigin)]
    public async Task The_native_server_lets_the_extension_write_with_its_device_token(string extensionOrigin)
    {
        var socket = UnixSocketHttp.SocketPathIn(_folder);
        _factory = AuditusApiFactory.StartOnUnixSocket(socket, NativeServerSettings());
        using var client = UnixSocketHttp.Client(socket, PublicHost);
        using var request = ExtensionWrite(PublicHost, extensionOrigin);
        request.Headers.Add(RequestGuardHeaders.FetchSiteHeaderName, RequestGuardHeaders.CrossSiteValue);

        var response = await client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [TestCase(PublicOrigin, false)]
    [TestCase(AttackerOrigin, true)]
    public async Task The_native_server_sends_the_permissions_policy_once_with_the_microphone(string origin, bool refused)
    {
        var socket = UnixSocketHttp.SocketPathIn(_folder);
        _factory = AuditusApiFactory.StartOnUnixSocket(socket, NativeServerSettings());
        using var client = UnixSocketHttp.Client(socket, PublicHost);

        var response = await client.SendAsync(ProxiedRequest(HttpMethod.Post, LoginPath, origin));

        (response.StatusCode == HttpStatusCode.Forbidden).ShouldBe(refused);
        response.Headers.GetValues(SecurityHeaderValues.PermissionsPolicyHeaderName).ShouldBe([SecurityHeaderValues.PermissionsPolicy]);
        response.Headers.GetValues(HeaderNames.ContentSecurityPolicy).ShouldBe([SecurityHeaderValues.ContentSecurityPolicy]);
    }

    [Test]
    public async Task A_session_cookie_issued_before_a_restart_of_the_native_server_stays_valid()
    {
        var settings = NativeServerSettings();
        var keyRing = Path.Combine(_folder, KeyRingFolderName);
        var firstSocket = UnixSocketHttp.SocketPathIn(Path.Combine(_folder, FirstRunFolderName));
        string cookie;
        using (var before = AuditusApiFactory.StartOnUnixSocket(firstSocket, settings, keyRingPath: keyRing))
        {
            using var client = UnixSocketHttp.Client(firstSocket, PublicHost);
            client.DefaultRequestHeaders.Add(RequestGuardHeaders.RequiredHeaderName, RequestGuardHeaders.RequiredHeaderValue);
            client.DefaultRequestHeaders.Add(ForwardedProtoHeader, Https);
            client.DefaultRequestHeaders.Add(RequestGuardHeaders.FetchSiteHeaderName, KcOriginRuleMiddleware.SameOriginValue);
            var setup = await InternetModeApiTests.SetupAsync(client, File.ReadAllText(_codeFile).Trim());
            setup.StatusCode.ShouldBe(HttpStatusCode.OK);
            cookie = setup.Headers.GetValues(HeaderNames.SetCookie)
                .Single(value => value.StartsWith(SessionCookie.InternetName, StringComparison.Ordinal))
                .Split(';')[0];
        }

        var secondSocket = UnixSocketHttp.SocketPathIn(Path.Combine(_folder, SecondRunFolderName));
        _factory = AuditusApiFactory.StartOnUnixSocket(secondSocket, settings, keyRingPath: keyRing);
        using var after = UnixSocketHttp.Client(secondSocket, PublicHost);
        var request = ProxiedRequest(HttpMethod.Get, StatePath);
        request.Headers.Add(HeaderNames.Cookie, cookie);

        var state = JsonDocument.Parse(await (await after.SendAsync(request)).Content.ReadAsStringAsync()).RootElement;

        state.GetProperty(SessionStateProperty).GetString().ShouldBe(SignedInState);
    }

    [Test]
    public void The_native_server_does_not_start_with_a_tcp_listener_beside_the_proxy_socket()
    {
        var socket = UnixSocketHttp.SocketPathIn(_folder);

        var failure = Should.Throw<Exception>(() =>
            _factory = AuditusApiFactory.StartOnUnixSocket(socket, NativeServerSettings(), loopbackListenerBesideSocket: true));

        failure.ToString().ShouldContain(KcHostingConfigurationCheck.CodeListenerProblem);
    }

    [Test]
    public void The_owner_s_computer_runs_the_library_defaults_with_the_extension_origins()
    {
        _factory = new AuditusApiFactory(settings: OfficeSettings());
        using var client = _factory.CreateClient();

        var options = LibraryOptions();

        AssertGuardsOn(options.Hosting);
        options.Hosting.AllowLanAccess.ShouldBeFalse();
        options.Hosting.LanHosts.ShouldBeEmpty();
        options.Hosting.AllowedCookieOrigins.ShouldBe([AuditusHostingProfile.DevelopmentUiOrigin]);
        _factory.Services.GetRequiredService<IOptions<HostFilteringOptions>>().Value.AllowedHosts
            .ShouldBe(KcHostingDefaults.LoopbackHostNames, ignoreOrder: true);
    }

    [Test]
    public async Task The_owner_s_computer_serves_its_own_page_reads_and_signed_in_writes()
    {
        _factory = new AuditusApiFactory(settings: OfficeSettings());
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri(OfficeOrigin) });
        await AuditusApiFactory.SignInAsync(client);

        var state = await client.GetAsync(StatePath);
        var logout = await client.SendAsync(Write(LogoutPath, OfficeAddress, OfficeOrigin));

        state.StatusCode.ShouldBe(HttpStatusCode.OK);
        logout.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task The_owner_s_computer_forwards_localhost_after_both_library_steps()
    {
        _factory = new AuditusApiFactory(settings: OfficeSettings());
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var read = await client.SendAsync(Read(StatePath, LocalhostAddress));
        var write = await client.SendAsync(Write(LogoutPath, LocalhostAddress, LocalhostOrigin, ForgedSessionCookie));

        read.StatusCode.ShouldBe(HttpStatusCode.PermanentRedirect);
        read.Headers.Location!.ToString().ShouldStartWith(OfficeOrigin);
        write.StatusCode.ShouldBe(HttpStatusCode.PermanentRedirect);
    }

    [Test]
    public async Task In_the_development_environment_of_the_test_host_the_ui_development_server_writes_with_the_session_cookie()
    {
        _factory = new AuditusApiFactory(settings: OfficeSettings());
        using var client = _factory.CreateClient();

        var response = await client.SendAsync(Write(LogoutPath, OfficeAddress, AuditusHostingProfile.DevelopmentUiOrigin, ForgedSessionCookie));

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task In_production_the_ui_development_server_may_not_write_with_the_session_cookie()
    {
        var settings = OfficeSettings();
        settings[WebHostDefaults.EnvironmentKey] = Environments.Production;
        _factory = new AuditusApiFactory(settings: settings);
        using var client = _factory.CreateClient();

        var response = await client.SendAsync(Write(LogoutPath, OfficeAddress, AuditusHostingProfile.DevelopmentUiOrigin, ForgedSessionCookie));

        LibraryOptions().Hosting.AllowedCookieOrigins.ShouldBeEmpty();
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [TestCase(false, HttpStatusCode.Forbidden)]
    [TestCase(true, HttpStatusCode.NoContent)]
    public async Task The_owner_s_computer_refuses_a_cookie_signed_write_without_origin_or_fetch_site(bool originRuleOff, HttpStatusCode expected)
    {
        _factory = new AuditusApiFactory(settings: OfficeSettings(), overrides: originRuleOff ? SwitchOff(LocalStep.OriginRule) : null);
        using var client = _factory.Server.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, LogoutPath) { Headers = { Host = OfficeAddress } };
        request.Headers.Add(RequestGuardHeaders.RequiredHeaderName, RequestGuardHeaders.RequiredHeaderValue);
        request.Headers.Add(HeaderNames.Cookie, ForgedSessionCookie);

        (await client.SendAsync(request)).StatusCode.ShouldBe(expected);
    }

    [TestCase(ChromeExtensionOrigin)]
    [TestCase(FirefoxExtensionOrigin)]
    public async Task The_owner_s_computer_lets_the_extension_write_with_its_device_token(string extensionOrigin)
    {
        _factory = new AuditusApiFactory(settings: OfficeSettings());
        using var client = _factory.CreateClient();

        var response = await client.SendAsync(ExtensionWrite(OfficeAddress, extensionOrigin));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task The_windows_installation_starts_with_its_setup_code_and_lets_the_extension_write()
    {
        _factory = new AuditusApiFactory(settings: WindowsInstallationSettings());
        using var client = _factory.CreateClient();

        var state = JsonDocument.Parse(await client.GetStringAsync(StatePath)).RootElement;
        var extensionWrite = await client.SendAsync(ExtensionWrite(OfficeAddress, ChromeExtensionOrigin));

        state.GetProperty(SetupCodeRequiredProperty).GetBoolean().ShouldBeTrue();
        extensionWrite.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        AssertGuardsOn(LibraryOptions().Hosting);
        var speech = LibraryOptions().Speech;
        speech.HasApiKey.ShouldBeFalse();
        speech.HasInstallKey.ShouldBeFalse();
    }

    [TestCase(AttackerHost)]
    [TestCase(RebindingAddress)]
    public async Task The_owner_s_computer_refuses_a_foreign_or_rebound_host_name(string host)
    {
        _factory = new AuditusApiFactory(settings: OfficeSettings());
        using var client = _factory.CreateClient();

        (await client.SendAsync(Read(StatePath, host))).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [TestCase(false, HttpStatusCode.BadRequest)]
    [TestCase(true, HttpStatusCode.OK)]
    public async Task The_owner_s_computer_with_a_wildcard_in_allowed_hosts_starts_and_still_refuses_a_foreign_host(
        bool hostFilterOff, HttpStatusCode expected)
    {
        var settings = OfficeSettings();
        settings[DeploymentDefaults.AllowedHostsKey] = WildcardAllowedHosts;
        _factory = new AuditusApiFactory(settings: settings, overrides: hostFilterOff ? SwitchOff(LocalStep.HostFilter) : null);
        using var client = _factory.CreateClient();

        (await client.SendAsync(Read(StatePath, AttackerHost))).StatusCode.ShouldBe(expected);
    }

    [TestCase(false, HttpStatusCode.Forbidden)]
    [TestCase(true, HttpStatusCode.NoContent)]
    public async Task The_owner_s_computer_refuses_a_cookie_signed_write_from_a_foreign_origin(bool originRuleOff, HttpStatusCode expected)
    {
        _factory = new AuditusApiFactory(settings: OfficeSettings(), overrides: originRuleOff ? SwitchOff(LocalStep.OriginRule) : null);
        using var client = _factory.CreateClient();

        var response = await client.SendAsync(Write(LogoutPath, OfficeAddress, AttackerOrigin, ForgedSessionCookie));

        response.StatusCode.ShouldBe(expected);
    }

    [TestCase(false, HttpStatusCode.Forbidden)]
    [TestCase(true, HttpStatusCode.Unauthorized)]
    public async Task The_owner_s_computer_refuses_an_extension_origin_that_carries_the_session_cookie(
        bool originRuleOff, HttpStatusCode expected)
    {
        _factory = new AuditusApiFactory(settings: OfficeSettings(), overrides: originRuleOff ? SwitchOff(LocalStep.OriginRule) : null);
        using var client = _factory.CreateClient();

        var response = await client.SendAsync(ExtensionWrite(OfficeAddress, ChromeExtensionOrigin, ForgedSessionCookie));

        response.StatusCode.ShouldBe(expected);
    }

    [Test]
    public void A_local_network_setup_gets_lan_access_with_exactly_the_names_of_allowed_hosts()
    {
        _factory = new AuditusApiFactory(settings: LanSettings());
        using var client = _factory.CreateClient();

        var options = LibraryOptions();

        AssertGuardsOn(options.Hosting);
        options.Hosting.AllowLanAccess.ShouldBeTrue();
        options.Hosting.LanHosts.ShouldBe([LanHost, LanAddress]);
        options.Hosting.AllowedCookieOrigins.ShouldBe([AuditusHostingProfile.DevelopmentUiOrigin]);
        options.Speech.CleanupUrl.ShouldBe(LanCleanupUrl);
        _factory.Services.GetRequiredService<IOptions<HostFilteringOptions>>().Value.AllowedHosts
            .ShouldBe(KcHostingDefaults.LoopbackHostNames.Concat([LanHost, LanAddress]), ignoreOrder: true);
    }

    [TestCase(LanNameAddress)]
    [TestCase(LanIpAddress)]
    [TestCase(OfficeAddress)]
    public async Task A_local_network_setup_serves_its_lan_names_and_this_computer(string host)
    {
        _factory = new AuditusApiFactory(settings: LanSettings());
        using var client = _factory.CreateClient();

        (await client.SendAsync(Read(StatePath, host))).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task A_local_network_setup_lets_its_own_lan_page_and_the_extension_write()
    {
        _factory = new AuditusApiFactory(settings: LanSettings());
        using var client = _factory.CreateClient();

        var pageWrite = await client.SendAsync(Write(LogoutPath, LanNameAddress, LanOrigin, ForgedSessionCookie));
        var extensionWrite = await client.SendAsync(ExtensionWrite(LanNameAddress, FirefoxExtensionOrigin));

        pageWrite.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        extensionWrite.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [TestCase(AttackerHost)]
    [TestCase(RebindingAddress)]
    public async Task A_local_network_setup_refuses_a_foreign_or_rebound_host_name(string host)
    {
        _factory = new AuditusApiFactory(settings: LanSettings());
        using var client = _factory.CreateClient();

        (await client.SendAsync(Read(StatePath, host))).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [TestCase(false, HttpStatusCode.Forbidden)]
    [TestCase(true, HttpStatusCode.NoContent)]
    public async Task A_local_network_setup_refuses_a_cookie_signed_write_from_a_foreign_origin(bool originRuleOff, HttpStatusCode expected)
    {
        _factory = new AuditusApiFactory(settings: LanSettings(), overrides: originRuleOff ? SwitchOff(LocalStep.OriginRule) : null);
        using var client = _factory.CreateClient();

        var response = await client.SendAsync(Write(LogoutPath, LanNameAddress, AttackerOrigin, ForgedSessionCookie));

        response.StatusCode.ShouldBe(expected);
    }

    [TestCase(false, HttpStatusCode.Forbidden)]
    [TestCase(true, HttpStatusCode.Unauthorized)]
    public async Task A_local_network_setup_refuses_an_extension_origin_that_carries_the_session_cookie(
        bool originRuleOff, HttpStatusCode expected)
    {
        _factory = new AuditusApiFactory(settings: LanSettings(), overrides: originRuleOff ? SwitchOff(LocalStep.OriginRule) : null);
        using var client = _factory.CreateClient();

        var response = await client.SendAsync(ExtensionWrite(LanNameAddress, ChromeExtensionOrigin, ForgedSessionCookie));

        response.StatusCode.ShouldBe(expected);
    }

    [TestCase(WildcardAllowedHosts)]
    [TestCase(AllowedHostsWithPort)]
    public void A_local_network_setup_with_names_the_filter_cannot_take_does_not_start_and_names_the_setting(string allowedHosts)
    {
        var settings = LanSettings();
        settings[DeploymentDefaults.AllowedHostsKey] = allowedHosts;
        _factory = new AuditusApiFactory(settings: settings);

        Should.Throw<Exception>(() => _factory.CreateClient()).ToString().ShouldContain(AuditusHostingProfile.LanAllowedHostsProblem);
    }

    [Test]
    public void Control_without_lan_access_a_local_network_setup_does_not_start()
    {
        _factory = new AuditusApiFactory(settings: LanSettings(), overrides: RefuseLanAccess);

        Should.Throw<Exception>(() => _factory.CreateClient()).ToString().ShouldContain(KcHostingConfigurationCheck.LanAccessRequiredProblem);
    }

    [Test]
    public void The_company_server_runs_the_library_server_mode_behind_its_proxy_network()
    {
        _factory = new AuditusApiFactory(speechServiceUrl: CompanySpeechUrl, settings: CompanyServerSettings());
        using var client = _factory.CreateClient();

        var options = LibraryOptions();

        AssertServerMode(options.Hosting);
        options.Hosting.TrustedProxyNetwork.ShouldBe(CompanyProxyNetwork);
        options.Mcp.ServerAccess.ShouldBe(McpServerAccess.Closed);
        _factory.Services.GetRequiredService<IOptions<HostFilteringOptions>>().Value.AllowedHosts.ShouldBe([PublicHost]);
        var speech = options.Speech;
        speech.NormalizedLocalSttUrl.ShouldBe(CompanySpeechUrl);
        speech.InstallKey.ShouldBe(SpeechKey);
        speech.IsKeyTransportAllowed().ShouldBeTrue();
    }

    [Test]
    public async Task The_company_server_serves_its_public_page_and_the_extension_behind_its_proxy()
    {
        _factory = new AuditusApiFactory(speechServiceUrl: CompanySpeechUrl, settings: CompanyServerSettings());
        using var client = _factory.CreateClient();

        var state = await client.SendAsync(Read(StatePath, PublicHost));
        var pageWrite = await client.SendAsync(Write(LogoutPath, PublicHost, PublicOrigin, InternetSessionCookie));
        var extensionWrite = await client.SendAsync(ExtensionWrite(PublicHost, ChromeExtensionOrigin));

        state.StatusCode.ShouldBe(HttpStatusCode.OK);
        pageWrite.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        extensionWrite.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [TestCase(AttackerHost)]
    [TestCase(DeploymentDefaults.LocalhostName)]
    [TestCase(OfficeAddress)]
    public async Task The_company_server_refuses_every_host_but_its_public_one(string host)
    {
        _factory = new AuditusApiFactory(speechServiceUrl: CompanySpeechUrl, settings: CompanyServerSettings());
        using var client = _factory.CreateClient();

        (await client.SendAsync(Read(StatePath, host))).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [TestCase(AttackerOrigin)]
    [TestCase(PlainPublicOrigin)]
    [TestCase(PlainLocalhostOrigin)]
    public async Task The_company_server_refuses_a_cookie_signed_write_from_any_other_origin(string origin)
    {
        _factory = new AuditusApiFactory(speechServiceUrl: CompanySpeechUrl, settings: CompanyServerSettings());
        using var client = _factory.CreateClient();

        var response = await client.SendAsync(Write(LogoutPath, PublicHost, origin, InternetSessionCookie));

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task The_company_server_refuses_an_extension_origin_that_carries_the_session_cookie()
    {
        _factory = new AuditusApiFactory(speechServiceUrl: CompanySpeechUrl, settings: CompanyServerSettings());
        using var client = _factory.CreateClient();

        var response = await client.SendAsync(ExtensionWrite(PublicHost, ChromeExtensionOrigin, InternetSessionCookie));

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private static string ForgedSessionCookie => $"{SessionCookie.Name}={ForgedSessionId}";

    private static string InternetSessionCookie => $"{SessionCookie.InternetName}={ForgedSessionId}";

    private CogiArtCommonOptions LibraryOptions() => _factory!.Services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value;

    private static void AssertServerMode(KcHostingOptions hosting)
    {
        hosting.Mode.ShouldBe(KcHostingMode.Server);
        hosting.PublicOrigin.ShouldBe(PublicOrigin);
        hosting.KeyRingPath.ShouldNotBeNullOrWhiteSpace();
        hosting.ContentSecurityPolicy.ShouldBe(SecurityHeaderValues.ContentSecurityPolicy);
        hosting.PermissionsPolicy.ShouldBe(SecurityHeaderValues.PermissionsPolicy);
        hosting.AllowLanAccess.ShouldBeFalse();
        hosting.LanHosts.ShouldBeEmpty();
        hosting.AllowedOrigins.ShouldBe([KcAllowedOrigins.ChromeExtensionWildcard, KcAllowedOrigins.FirefoxExtensionWildcard]);
        hosting.AllowedCookieOrigins.ShouldBeEmpty();
        hosting.OriginRuleCookieNames.ShouldBe([SessionCookie.Name, PasskeyCookie.Name]);
        hosting.OriginRuleExemptPaths.ShouldBe([McpRoutes.Pattern]);
    }

    private static void AssertGuardsOn(KcHostingOptions hosting)
    {
        hosting.Mode.ShouldBe(KcHostingMode.Local);
        hosting.LocalHostFilteringEnabled.ShouldBeTrue();
        hosting.LocalOriginRuleEnabled.ShouldBeTrue();
        hosting.AllowTauriOrigins.ShouldBeFalse();
        hosting.AllowedOrigins.ShouldBe([KcAllowedOrigins.ChromeExtensionWildcard, KcAllowedOrigins.FirefoxExtensionWildcard]);
        hosting.OriginRuleCookieNames.ShouldBe([SessionCookie.Name, PasskeyCookie.Name]);
        hosting.OriginRuleExemptPaths.ShouldBe([McpRoutes.Pattern]);
    }

    private Dictionary<string, string?> NativeServerSettings()
    {
        var settings = InternetModeApiTests.InternetSettings(_codeFile, null);
        settings[SpeechApiKeySetting] = SpeechKey;
        return settings;
    }

    private Dictionary<string, string?> CompanyServerSettings()
    {
        var settings = InternetModeApiTests.InternetSettings(_codeFile, CompanyProxyNetwork);
        settings[DeploymentDefaults.UrlsKey] = CompanyListener;
        settings[SpeechApiKeySetting] = SpeechKey;
        settings[InternalServiceHostSetting] = CompanySpeechHost;
        return settings;
    }

    private static Dictionary<string, string?> OfficeSettings() => new()
    {
        [DeploymentDefaults.UrlsKey] = OfficeListener,
    };

    private Dictionary<string, string?> WindowsInstallationSettings() => new()
    {
        [DeploymentDefaults.UrlsKey] = OfficeListener,
        [RequireSetupCodeSetting] = bool.TrueString,
        [SetupCodePathSetting] = _codeFile,
    };

    private static Dictionary<string, string?> LanSettings() => new()
    {
        [DeploymentDefaults.UrlsKey] = LanListener,
        [DeploymentDefaults.AllowedHostsKey] = LanAllowedHosts,
        [AuditusApiFactory.SpeechCleanupUrlKey] = LanCleanupUrl,
    };

    private static HttpRequestMessage ProxiedRequest(HttpMethod method, string path, string? origin = null)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Add(RequestGuardHeaders.RequiredHeaderName, RequestGuardHeaders.RequiredHeaderValue);
        request.Headers.Add(ForwardedProtoHeader, Https);
        if (origin is not null)
        {
            request.Headers.Add(HeaderNames.Origin, origin);
        }

        return request;
    }

    private static HttpRequestMessage Read(string path, string host) =>
        new(HttpMethod.Get, path) { Headers = { Host = host } };

    private static HttpRequestMessage Write(string path, string host, string origin, string? cookie = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path) { Headers = { Host = host } };
        request.Headers.Add(HeaderNames.Origin, origin);
        request.Headers.Add(RequestGuardHeaders.RequiredHeaderName, RequestGuardHeaders.RequiredHeaderValue);
        if (cookie is not null)
        {
            request.Headers.Add(HeaderNames.Cookie, cookie);
        }

        return request;
    }

    private static HttpRequestMessage ExtensionWrite(string host, string origin, string? cookie = null)
    {
        var request = Write(DeviceEntriesPath, host, origin, cookie);
        request.Content = new StringContent(EmptyJson);
        request.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(MediaTypeNames.Application.Json);
        request.Headers.Authorization = new AuthenticationHeaderValue(Bearer, DeviceToken);
        return request;
    }

    private static Action<IServiceCollection> SwitchOff(LocalStep step) => services =>
        services.PostConfigure<CogiArtCommonOptions>(options =>
        {
            if (step == LocalStep.HostFilter)
            {
                options.Hosting.LocalHostFilteringEnabled = false;
            }
            else
            {
                options.Hosting.LocalOriginRuleEnabled = false;
            }
        });

    private static void RefuseLanAccess(IServiceCollection services) =>
        services.PostConfigure<CogiArtCommonOptions>(options => options.Hosting.AllowLanAccess = false);
}
