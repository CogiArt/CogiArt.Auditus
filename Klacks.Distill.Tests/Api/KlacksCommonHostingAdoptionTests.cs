// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Headers;
using System.Net.Mime;
using System.Text.Json;
using Klacks.Common.Api.Core;
using Klacks.Common.Api.Hosting;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The hosting area of the Klacks.Common library on the composed application host, once per way Distill is installed: the native
/// server (internet mode, Caddy on the unix socket, the public host), the company server (internet mode, the proxy over a private
/// network, a listener on the container address, the speech service of the same server with a client key), the owner's computer as the
/// Windows installation sets it up (local mode on 127.0.0.1, setup code, Klacks.Stt without a key) and a local network (local mode on
/// every interface, the LAN name of the computer, a cleanup service on a private address). Each one starts and serves a request; the
/// browser extension's write (device token, its own origin, no cookie) reaches Distill. The library stays in its local mode with its host
/// filter, Origin rule and binding refusal switched off, so Distill's own rules decide; each control case switches one of them back on and
/// shows the setup that it would break. Every on/off switch and enum of the library's hosting options is listed as reviewed, so a later
/// pin that adds one fails here until it is looked at.
/// </summary>
[TestFixture]
[NonParallelizable]
public class KlacksCommonHostingAdoptionTests
{
    private const string PublicOrigin = "https://distill.klacks-software.ch";
    private const string PublicHost = "distill.klacks-software.ch";
    private const string CompanyProxyNetwork = "10.213.0.66/32";
    private const string CompanyListener = "http://10.213.0.67:8080";
    private const string CompanySpeechUrl = "http://distill-stt:8000/";
    private const string CompanySpeechHost = "distill-stt";
    private const string SpeechKey = "hosting-speech-key-marker-3f81";
    private const string OfficeListener = "http://127.0.0.1:5080";
    private const string LanListener = "http://0.0.0.0:5080";
    private const string LanHost = "distill.lan";
    private const string LanAllowedHosts = "distill.lan;localhost;127.0.0.1";
    private const string LanCleanupUrl = "http://192.168.1.20:8081/";
    private const string ExtensionOrigin = "chrome-extension://abcdefghijklmnopabcdefghijklmnop";
    private const string DeviceEntriesPath = "/api/vault/device/entries";
    private const string DeviceToken = "not-a-device-token";
    private const string EmptyJson = "{}";
    private const string StatePath = "/api/session";
    private const string LoginPath = "/api/session/login";
    private const string SetupCodeRequiredProperty = "setupCodeRequired";
    private const string Bearer = "Bearer";
    private const string ForwardedProtoHeader = "X-Forwarded-Proto";
    private const string Https = "https";
    private const string SpeechApiKeySetting = "Distill:Speech:ApiKey";
    private const string InternalServiceHostSetting = "Distill:Speech:InternalServiceHost";
    private const string RequireSetupCodeSetting = "Distill:Deployment:RequireSetupCode";
    private const string SetupCodePathSetting = "Distill:Deployment:SetupCodePath";

    private string _folder = null!;
    private string _codeFile = null!;
    private DistillApiFactory? _factory;

    private static readonly string[] ReviewedHostingSwitches =
    [
        nameof(KcHostingOptions.Mode),
        nameof(KcHostingOptions.AllowTauriOrigins),
        nameof(KcHostingOptions.AllowLanAccess),
        nameof(KcHostingOptions.LocalOriginRuleEnabled),
        nameof(KcHostingOptions.LocalHostFilteringEnabled),
        nameof(KcHostingOptions.HstsIncludeSubDomains),
        nameof(KcHostingOptions.HstsPreload),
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
        _folder = Path.Combine(Path.GetTempPath(), $"distill-hosting-{Guid.NewGuid():N}");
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
    public void Every_setup_keeps_the_library_in_the_local_mode_with_its_own_steps_switched_off()
    {
        _factory = new DistillApiFactory();
        using var client = _factory.CreateClient();

        var options = _factory.Services.GetRequiredService<IOptions<KlacksCommonOptions>>().Value;

        options.Hosting.Mode.ShouldBe(KcHostingMode.Local);
        options.Hosting.LocalHostFilteringEnabled.ShouldBeFalse();
        options.Hosting.LocalOriginRuleEnabled.ShouldBeFalse();
        options.Hosting.AllowLanAccess.ShouldBeTrue();
        options.Mcp.Enabled.ShouldBeFalse();
        options.Llm.Enabled.ShouldBeFalse();
    }

    [Test]
    public async Task The_native_server_behind_caddy_on_the_unix_socket_serves_the_public_host_and_its_writes()
    {
        var socket = UnixSocketHttp.SocketPathIn(_folder);
        _factory = DistillApiFactory.StartOnUnixSocket(socket, NativeServerSettings());
        using var client = UnixSocketHttp.Client(socket, PublicHost);

        var state = await client.SendAsync(ProxiedRequest(HttpMethod.Get, StatePath));
        var login = await client.SendAsync(ProxiedRequest(HttpMethod.Post, LoginPath, PublicOrigin));

        state.StatusCode.ShouldBe(HttpStatusCode.OK);
        state.Headers.Contains(HeaderNames.StrictTransportSecurity).ShouldBeTrue();
        login.StatusCode.ShouldNotBe(HttpStatusCode.Forbidden);
        login.StatusCode.ShouldNotBe(HttpStatusCode.BadRequest);
        var speech = _factory.Services.GetRequiredService<IOptions<KlacksCommonOptions>>().Value.Speech;
        speech.ApiKey.ShouldBe(SpeechKey);
        speech.InstallKey.ShouldBe(SpeechKey);
    }

    [TestCase(LocalStep.HostFilter, HttpStatusCode.BadRequest)]
    [TestCase(LocalStep.OriginRule, HttpStatusCode.Forbidden)]
    public async Task Control_with_a_local_step_of_the_library_switched_on_the_native_server_refuses_its_public_requests(
        LocalStep step, HttpStatusCode refusal)
    {
        var socket = UnixSocketHttp.SocketPathIn(_folder);
        _factory = DistillApiFactory.StartOnUnixSocket(socket, NativeServerSettings(), SwitchOn(step));
        using var client = UnixSocketHttp.Client(socket, PublicHost);

        var response = step == LocalStep.HostFilter
            ? await client.SendAsync(ProxiedRequest(HttpMethod.Get, StatePath))
            : await client.SendAsync(ProxiedRequest(HttpMethod.Post, LoginPath, PublicOrigin));

        response.StatusCode.ShouldBe(refusal);
    }

    [Test]
    public async Task The_company_server_with_its_proxy_network_and_container_listener_starts_and_serves_the_public_host()
    {
        _factory = new DistillApiFactory(speechServiceUrl: CompanySpeechUrl, settings: CompanyServerSettings());
        using var client = _factory.CreateClient();

        var response = await client.SendAsync(new HttpRequestMessage(HttpMethod.Get, StatePath) { Headers = { Host = PublicHost } });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var speech = _factory.Services.GetRequiredService<IOptions<KlacksCommonOptions>>().Value.Speech;
        speech.NormalizedLocalSttUrl.ShouldBe(CompanySpeechUrl);
        speech.InstallKey.ShouldBe(SpeechKey);
        speech.IsKeyTransportAllowed().ShouldBeTrue();
    }

    [Test]
    public void Control_without_lan_access_the_company_server_does_not_start()
    {
        _factory = new DistillApiFactory(speechServiceUrl: CompanySpeechUrl, settings: CompanyServerSettings(), overrides: RefuseLanAccess);

        Should.Throw<Exception>(() => _factory.CreateClient()).ToString().ShouldContain(KcHostingConfigurationCheck.LanAccessRequiredProblem);
    }

    [Test]
    public async Task The_office_pc_starts_on_this_computer_installs_without_a_key_and_lets_the_extension_write()
    {
        _factory = new DistillApiFactory(settings: OfficePcSettings());
        using var client = _factory.CreateClient();

        var state = JsonDocument.Parse(await client.GetStringAsync(StatePath)).RootElement;
        var extensionWrite = await client.SendAsync(ExtensionWrite());

        state.GetProperty(SetupCodeRequiredProperty).GetBoolean().ShouldBeTrue();
        extensionWrite.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        var speech = _factory.Services.GetRequiredService<IOptions<KlacksCommonOptions>>().Value.Speech;
        speech.HasApiKey.ShouldBeFalse();
        speech.HasInstallKey.ShouldBeFalse();
    }

    [Test]
    public async Task Control_with_the_library_origin_rule_switched_on_the_extension_write_is_refused()
    {
        _factory = new DistillApiFactory(settings: OfficePcSettings(), overrides: SwitchOn(LocalStep.OriginRule));
        using var client = _factory.CreateClient();

        (await client.SendAsync(ExtensionWrite())).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task A_local_network_setup_starts_on_every_interface_and_serves_its_lan_name()
    {
        _factory = new DistillApiFactory(settings: LanSettings());
        using var client = _factory.CreateClient();

        var state = await client.SendAsync(new HttpRequestMessage(HttpMethod.Get, StatePath) { Headers = { Host = LanHost } });
        var extensionWrite = await client.SendAsync(ExtensionWrite(LanHost));

        state.StatusCode.ShouldBe(HttpStatusCode.OK);
        extensionWrite.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        _factory.Services.GetRequiredService<IOptions<KlacksCommonOptions>>().Value.Speech.CleanupUrl.ShouldBe(LanCleanupUrl);
    }

    [Test]
    public void Control_without_lan_access_a_local_network_setup_does_not_start()
    {
        _factory = new DistillApiFactory(settings: LanSettings(), overrides: RefuseLanAccess);

        Should.Throw<Exception>(() => _factory.CreateClient()).ToString().ShouldContain(KcHostingConfigurationCheck.LanAccessRequiredProblem);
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

    private Dictionary<string, string?> OfficePcSettings() => new()
    {
        [DeploymentDefaults.UrlsKey] = OfficeListener,
        [RequireSetupCodeSetting] = bool.TrueString,
        [SetupCodePathSetting] = _codeFile,
    };

    private static Dictionary<string, string?> LanSettings() => new()
    {
        [DeploymentDefaults.UrlsKey] = LanListener,
        [DeploymentDefaults.AllowedHostsKey] = LanAllowedHosts,
        [DistillApiFactory.SpeechCleanupUrlKey] = LanCleanupUrl,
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

    private static HttpRequestMessage ExtensionWrite(string? host = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, DeviceEntriesPath) { Content = new StringContent(EmptyJson) };
        request.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(MediaTypeNames.Application.Json);
        request.Headers.Authorization = new AuthenticationHeaderValue(Bearer, DeviceToken);
        request.Headers.Add(HeaderNames.Origin, ExtensionOrigin);
        request.Headers.Add(RequestGuardHeaders.RequiredHeaderName, RequestGuardHeaders.RequiredHeaderValue);
        if (host is not null)
        {
            request.Headers.Host = host;
        }

        return request;
    }

    private static Action<IServiceCollection> SwitchOn(LocalStep step) => services =>
        services.PostConfigure<KlacksCommonOptions>(options =>
        {
            if (step == LocalStep.HostFilter)
            {
                options.Hosting.LocalHostFilteringEnabled = true;
            }
            else
            {
                options.Hosting.LocalOriginRuleEnabled = true;
            }
        });

    private static void RefuseLanAccess(IServiceCollection services) =>
        services.PostConfigure<KlacksCommonOptions>(options => options.Hosting.AllowLanAccess = false);
}
