// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Mcp;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Presentation.Constants;
using CogiArt.Auditus.Tests.Integration;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Mcp;
using CogiArt.Common.Api.Mcp.Tokens;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// MCP for programs on the same server (<c>Auditus:Mcp:AllowFromSameMachine</c> in the internet mode), on the whole application over a
/// real unix domain socket, the way Caddy reaches it: the owner signs in from outside, switches MCP on and creates a token through the
/// real routes, and <c>/mcp</c> answers only when the address the proxy reports is loopback. Every other caller gets the 404 of the
/// switched-off state, with a valid token too, whatever headers it adds itself; a caller that is not the proxy socket never counts.
/// Root's <c>--app-token</c> runs as the real program in a process of its own, because it hands a secret only to a pipe.
/// </summary>
[TestFixture]
public class McpSameMachineApiTests
{
    private const string PublicHost = "auditus.example.org";
    private const string PublicOrigin = "https://auditus.example.org";
    private const string ProxyNetwork = "172.30.0.0/24";
    private const string McpPath = "/mcp";
    private const string SettingsPath = "/api/mcp-access";
    private const string TokensPath = "/api/mcp/tokens";
    private const string LibrarySettingsPath = "/api/mcp/settings";
    private const string AllowKey = "Auditus:Mcp:AllowFromSameMachine";
    private const string AllowedKey = "Auditus:Mcp:Allowed";
    private const string SpeechApiKeySetting = "Speech:ApiKey";
    private const string SpeechKey = "same-machine-test-speech-key";
    private const string ForwardedFor = "X-Forwarded-For";
    private const string ForwardedProto = "X-Forwarded-Proto";
    private const string OwnerAddress = "198.51.100.7";
    private const string Loopback = "127.0.0.1";
    private const string Outside = "203.0.113.9";
    private const string Label = "ratio";
    private const string ListAccounts = "list_accounts";
    private const string Sentinel = "Vera Testname";
    private const string BearerChallenge = "Bearer";
    private static readonly TimeSpan PastFreshness = TimeSpan.FromMinutes(16);

    private static readonly TimeSpan CommandLimit = TimeSpan.FromMinutes(2);

    private static readonly string[] RatioTools =
    [
        "list_notes", "count_notes", "get_note", "list_failed_messages", "list_bulk_messages", "search_notes", "list_accounts",
        "get_pipeline_status", "get_token_budget", "get_assistant_state", "explain_auditus",
    ];

    private Dictionary<string, string?> _settings = null!;
    private string _folder = null!;
    private string _codeFile = null!;
    private string _socket = null!;
    private AuditusApiFactory? _factory;
    private HttpClient? _client;
    private string _cookie = string.Empty;
    private AdjustableTimeProvider _clock = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _folder = Path.Combine(Path.GetTempPath(), $"auditus-same-{Guid.NewGuid():N}");
        _codeFile = Path.Combine(_folder, SetupCodeRules.FileName);
        _socket = UnixSocketHttp.SocketPathIn(_folder);
        _clock = new AdjustableTimeProvider(DateTimeOffset.UtcNow);
        _cookie = string.Empty;
    }

    [TearDown]
    public async Task TearDown()
    {
        _client?.Dispose();
        _client = null;
        _factory?.Dispose();
        _factory = null;
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [TestCase(Loopback)]
    [TestCase("127.4.5.6")]
    [TestCase("::1")]
    [TestCase("::ffff:127.0.0.1")]
    public async Task A_program_on_the_same_server_uses_mcp_with_its_token(string address)
    {
        var token = await StartWithTokenAsync();

        (await ToolsAsync(token, address)).ShouldNotBeEmpty();
        ServerAccess().ShouldBe(McpServerAccess.ThisMachine);
    }

    [Test]
    public async Task Root_s_yes_lets_ratio_use_the_eleven_reading_tools_until_the_owner_revokes_it()
    {
        await StartAsync(allow: true);

        var token = await IssueAsync();

        token.ShouldStartWith(McpDefaults.ServerTokenPrefix);
        (await ToolsAsync(token, Loopback)).ShouldBe(RatioTools, ignoreOrder: true);
        await ShouldBeClosedAsync(await McpAsync(token, Outside));
        var listed = (await ReadTokensAsync()).ShouldHaveSingleItem();
        listed.GetProperty("label").GetString().ShouldBe(McpDefaults.RatioLabel);
        listed.GetProperty("scope").GetString().ShouldBe(McpScopes.Masked);
        (await RunCommandAsync("issue", McpDefaults.RatioApp)).ExitCode.ShouldBe(KcAppTokenCommandLine.AlreadyActiveExitCode);

        (await OwnerAsync(HttpMethod.Delete, $"{TokensPath}/{listed.GetProperty("id").GetGuid()}", body: null)).IsSuccessStatusCode.ShouldBeTrue();

        (await McpAsync(token, Loopback)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        var (exitCode, output, _) = await RunCommandAsync("issue", McpDefaults.RatioApp);
        exitCode.ShouldBe(KcAppTokenCommandLine.ConsentNeededExitCode);
        output.ShouldBeEmpty();
    }

    [Test]
    public async Task Root_s_no_is_kept_and_opens_nothing_until_a_new_yes()
    {
        await StartAsync(allow: true);

        (await RunCommandAsync("deny", McpDefaults.RatioApp)).ExitCode.ShouldBe(KcAppTokenCommandLine.SucceededExitCode);
        (await RunCommandAsync("issue", McpDefaults.RatioApp)).ExitCode.ShouldBe(KcAppTokenCommandLine.ConsentNeededExitCode);
        (await ReadSettingsAsync()).GetProperty("enabled").GetBoolean().ShouldBeFalse();

        (await ToolsAsync(await IssueAsync(KcAppTokenCommandLine.AgainSwitch), Loopback)).Count.ShouldBe(RatioTools.Length);
    }

    [Test]
    public async Task An_owner_who_switched_the_tools_off_is_not_overruled()
    {
        await StartAsync(allow: true);
        (await OwnerAsync(HttpMethod.Put, SettingsPath, new { enabled = false })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var (exitCode, output, _) = await RunCommandAsync("issue", McpDefaults.RatioApp, KcAppTokenCommandLine.AgainSwitch);

        exitCode.ShouldBe(KcAppTokenCommandLine.FailedExitCode);
        output.ShouldBeEmpty();
        (await ReadSettingsAsync()).GetProperty("enabled").GetBoolean().ShouldBeFalse();
        (await ReadTokensAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task Tools_switched_off_while_the_token_is_made_stay_off_and_nothing_is_handed_over()
    {
        await StartAsync(allow: true);
        await using var holding = TestDatabase.CreateContext();
        await using var hold = await holding.Database.BeginTransactionAsync();
        await holding.Database.ExecuteSqlRawAsync(McpTables.LockSql);
        var issuing = RunCommandAsync("issue", McpDefaults.RatioApp);
        await AfterRestoreLockOrderTests.WaitForALockWaitAsync(issuing);
        (await OwnerAsync(HttpMethod.Put, SettingsPath, new { enabled = false })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await hold.CommitAsync();

        var (exitCode, output, _) = await issuing;

        exitCode.ShouldBe(KcAppTokenCommandLine.FailedExitCode);
        output.ShouldBeEmpty();
        (await ReadSettingsAsync()).GetProperty("enabled").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task The_token_of_the_owner_outlives_the_yes_and_the_no_to_ratio()
    {
        var own = await StartWithTokenAsync();

        var issued = await IssueAsync();
        (await RunCommandAsync("deny", McpDefaults.RatioApp)).ExitCode.ShouldBe(KcAppTokenCommandLine.SucceededExitCode);

        (await McpAsync(issued, Loopback)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await ToolsAsync(own, Loopback)).ShouldNotBeEmpty();
    }

    [Test]
    public async Task Without_the_setting_or_for_another_app_nothing_is_issued()
    {
        await StartAsync(allow: false);

        var closed = await RunCommandAsync("issue", McpDefaults.RatioApp);
        var unknown = await RunCommandAsync("status", "dictor");

        closed.ExitCode.ShouldBe(KcAppTokenCommandLine.FailedExitCode);
        closed.Output.ShouldBeEmpty();
        unknown.ExitCode.ShouldBe(KcAppTokenCommandLine.UsageExitCode);
        (await RunCommandAsync("status", McpDefaults.RatioApp)).Output.Trim().ShouldBe("state=none");
    }

    [Test]
    public async Task Only_ratio_s_own_token_reads_who_stands_behind_a_placeholder_and_only_beside_the_result()
    {
        var own = await StartWithTokenAsync();
        await SeedAccountAsync(Sentinel);
        var issued = await IssueAsync();

        var forRatio = await CallAsync(issued, ListAccounts);
        var forTheOwner = await CallAsync(own, ListAccounts);

        var text = forRatio.Content.OfType<TextContentBlock>().ShouldHaveSingleItem().Text;
        text.ShouldContain("NAME-");
        text.ShouldNotContain(Sentinel);
        forRatio.StructuredContent.ShouldBeNull();
        var names = forRatio.Meta.ShouldNotBeNull()[McpDefaults.ReadableNamesMetaKey]!.AsObject();
        names.Select(pair => pair.Value!.GetValue<string>()).ShouldContain(Sentinel);
        names.ShouldAllBe(pair => text.Contains(pair.Key));
        (forTheOwner.Meta?.ContainsKey(McpDefaults.ReadableNamesMetaKey) ?? false).ShouldBeFalse();
        forTheOwner.Content.OfType<TextContentBlock>().ShouldHaveSingleItem().Text.ShouldNotContain(Sentinel);
    }

    private async Task<CallToolResult> CallAsync(string token, string tool)
    {
        using var proxy = UnixSocketHttp.Client(_socket, PublicHost);
        proxy.DefaultRequestHeaders.Add(ForwardedFor, Loopback);
        var transport = new HttpClientTransport(
            new HttpClientTransportOptions
            {
                Endpoint = new Uri(proxy.BaseAddress!, McpPath),
                TransportMode = HttpTransportMode.StreamableHttp,
                AdditionalHeaders = new Dictionary<string, string> { [HeaderNames.Authorization] = $"Bearer {token}" },
            },
            proxy,
            ownsHttpClient: false);
        await using var mcp = await McpClient.CreateAsync(transport);

        return await mcp.CallToolAsync(tool);
    }

    private static async Task SeedAccountAsync(string name)
    {
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Imap, AuthKind = SourceAuthKind.Password, DisplayName = name,
            Host = "mail.example.org", Port = 993, UseSsl = true, UserName = "owner-handle", ProtectedSecret = "protected",
            Folder = string.Empty, IsEnabled = true, ProcessingMode = SourceProcessingMode.Distill,
        };
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(account);
        await context.SaveChangesAsync();
    }

    private async Task<string> IssueAsync(params string[] again)
    {
        var (exitCode, output, error) = await RunCommandAsync(["issue", McpDefaults.RatioApp, .. again]);
        exitCode.ShouldBe(KcAppTokenCommandLine.SucceededExitCode, error);
        var line = output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ShouldHaveSingleItem();
        var token = JsonDocument.Parse(line[line.IndexOf('{')..]).RootElement.GetProperty("token").GetString()!;
        error.ShouldNotContain(token);
        return token;
    }

    /// <summary>The program itself with the settings of the running server, its standard output joined to a pipe.</summary>
    private async Task<(int ExitCode, string Output, string Error)> RunCommandAsync(params string[] arguments)
    {
        var start = new ProcessStartInfo("dotnet", [typeof(Program).Assembly.Location, KcAppTokenCommandLine.Switch, .. arguments])
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = AppContext.BaseDirectory,
        };
        var configuration = _factory!.Services.GetRequiredService<IConfiguration>();
        foreach (var key in _settings.Keys.Concat([WebHostDefaults.ServerUrlsKey, TestDatabase.ConnectionKey, "Security:KeyRingPath"]))
        {
            start.Environment[key.Replace(":", "__", StringComparison.Ordinal)] = configuration[key];
        }

        start.Environment["ASPNETCORE_ENVIRONMENT"] = Environments.Production;
        using var process = Process.Start(start)!;
        using var limit = new CancellationTokenSource(CommandLimit);
        var output = process.StandardOutput.ReadToEndAsync(limit.Token);
        var error = process.StandardError.ReadToEndAsync(limit.Token);
        try
        {
            await process.WaitForExitAsync(limit.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw;
        }

        return (process.ExitCode, await output, await error);
    }

    private async Task<List<JsonElement>> ReadTokensAsync()
    {
        var response = await OwnerAsync(HttpMethod.Get, TokensPath, body: null);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return [.. JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.EnumerateArray()];
    }

    private async Task<IReadOnlyList<string>> ToolsAsync(string token, string address)
    {
        using var proxy = UnixSocketHttp.Client(_socket, PublicHost);
        proxy.DefaultRequestHeaders.Add(ForwardedFor, address);
        var transport = new HttpClientTransport(
            new HttpClientTransportOptions
            {
                Endpoint = new Uri(proxy.BaseAddress!, McpPath),
                TransportMode = HttpTransportMode.StreamableHttp,
                AdditionalHeaders = new Dictionary<string, string> { [HeaderNames.Authorization] = $"Bearer {token}" },
            },
            proxy,
            ownsHttpClient: false);
        await using var mcp = await McpClient.CreateAsync(transport);

        return [.. (await mcp.ListToolsAsync()).Select(tool => tool.Name)];
    }

    [Test]
    public async Task A_program_on_the_same_server_without_a_token_is_401()
    {
        await StartWithTokenAsync();

        var response = await McpAsync(token: null, forwardedFor: Loopback);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.WwwAuthenticate.ToString().ShouldBe(BearerChallenge);
    }

    [TestCase(Outside)]
    [TestCase("192.168.1.20")]
    [TestCase("10.0.0.1")]
    [TestCase("::ffff:203.0.113.9")]
    [TestCase("2001:db8::1")]
    [TestCase("0.0.0.0")]
    [TestCase("127.0.0.1, 203.0.113.9")]
    [TestCase("127.0.0.1, not-an-address")]
    [TestCase("localhost")]
    [TestCase(null)]
    public async Task From_outside_or_without_a_readable_address_mcp_is_404_even_with_a_valid_token(string? forwardedFor)
    {
        var token = await StartWithTokenAsync();

        await ShouldBeClosedAsync(await McpAsync(token, forwardedFor));
        await ShouldBeClosedAsync(await McpAsync(token: null, forwardedFor));
    }

    [TestCase("Forwarded", "for=127.0.0.1")]
    [TestCase("X-Real-IP", Loopback)]
    [TestCase("X-Original-For", Loopback)]
    [TestCase("X-Client-IP", Loopback)]
    [TestCase("CF-Connecting-IP", Loopback)]
    public async Task No_other_header_makes_an_outside_caller_local(string header, string value)
    {
        var token = await StartWithTokenAsync();

        await ShouldBeClosedAsync(await McpAsync(token, Outside, (header, value)));
        await ShouldBeClosedAsync(await McpAsync(token, forwardedFor: null, (header, value)));
    }

    [Test]
    public async Task A_program_on_the_same_server_with_a_foreign_origin_is_403()
    {
        var token = await StartWithTokenAsync();

        var response = await McpAsync(token, Loopback, (HeaderNames.Origin, "https://evil.example"));

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task From_outside_a_foreign_origin_is_404_as_well()
    {
        var token = await StartWithTokenAsync();

        await ShouldBeClosedAsync(await McpAsync(token, Outside, (HeaderNames.Origin, "https://evil.example")));
    }

    [Test]
    public async Task With_the_switch_off_again_a_program_on_the_same_server_is_404()
    {
        var token = await StartWithTokenAsync();

        (await OwnerAsync(HttpMethod.Put, SettingsPath, new { enabled = false })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await ShouldBeNotFoundAsync(await McpAsync(token, Loopback));
    }

    [Test]
    public async Task Without_the_setting_everything_is_as_before_for_loopback_too()
    {
        await StartAsync(allow: false);
        var token = await StoreSwitchAndTokenAsync();

        ServerAccess().ShouldBe(McpServerAccess.Closed);
        await ShouldBeClosedAsync(await McpAsync(token, Loopback));
        var settings = await ReadSettingsAsync();
        settings.GetProperty("enabled").GetBoolean().ShouldBeFalse();
        settings.GetProperty("sameMachineOnly").GetBoolean().ShouldBeFalse();
        await ShouldBeRefusedAsync(
            await OwnerAsync(HttpMethod.Put, SettingsPath, new { enabled = true }), nameof(UpdateMcpSettingsResult.NotAvailableInInternetMode));
        await ShouldBeRefusedAsync(
            await OwnerAsync(HttpMethod.Post, TokensPath, new { label = Label }), nameof(McpTokenRefusal.NotAvailableInInternetMode));
    }

    [Test]
    public async Task Forbidden_by_the_configuration_the_setting_opens_nothing()
    {
        await StartAsync(allow: true, allowedByConfiguration: false);
        var token = await StoreSwitchAndTokenAsync();

        ServerAccess().ShouldBe(McpServerAccess.Closed);
        await ShouldBeClosedAsync(await McpAsync(token, Loopback));
        (await ReadSettingsAsync()).GetProperty("sameMachineOnly").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task With_a_proxy_over_tcp_the_setting_is_ignored_and_the_route_is_closed()
    {
        var settings = InternetModeApiTests.InternetSettings(_codeFile, ProxyNetwork);
        settings[AllowKey] = bool.TrueString;
        _factory = new AuditusApiFactory(settings: settings);
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri(PublicOrigin) });
        using var request = McpRequest(token: null, forwardedFor: Loopback);

        var response = await client.SendAsync(request);

        _factory.Services.GetRequiredService<McpSameMachineAccess>().IsOn.ShouldBeFalse();
        ServerAccess().ShouldBe(McpServerAccess.Closed);
        await ShouldBeClosedAsync(response);
    }

    [Test]
    public async Task A_token_of_the_local_mode_is_401_on_a_server_that_holds_the_switch_on()
    {
        await StartAsync(allow: true);
        var carried = await StoreSwitchAndTokenAsync(McpDefaults.TokenPrefix);
        var ofThisServer = await StoreSwitchAndTokenAsync(McpDefaults.ServerTokenPrefix);

        var refused = await McpAsync(carried, Loopback);
        var accepted = await McpAsync(ofThisServer, Loopback);

        refused.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        refused.Headers.WwwAuthenticate.ToString().ShouldBe(BearerChallenge);
        accepted.StatusCode.ShouldNotBe(HttpStatusCode.Unauthorized);
        accepted.StatusCode.ShouldNotBe(HttpStatusCode.NotFound);
    }

    [TestCase("/MCP")]
    [TestCase("//mcp")]
    [TestCase("/mcp/")]
    public async Task From_outside_no_other_spelling_of_the_path_reaches_mcp(string path)
    {
        var token = await StartWithTokenAsync();

        await ShouldBeClosedAsync(await McpAsync(token, Outside, path, (RequestGuardHeaders.RequiredHeaderName, RequestGuardHeaders.RequiredHeaderValue)));
        await ShouldBeClosedAsync(await McpAsync(token, Outside, path));
    }

    [TestCase("/MCP")]
    [TestCase("//mcp")]
    [TestCase("/mcp/")]
    public async Task From_the_same_server_another_spelling_of_the_path_passes_the_gate(string path)
    {
        await StartWithTokenAsync();

        var response = await McpAsync(token: null, Loopback, path, (RequestGuardHeaders.RequiredHeaderName, RequestGuardHeaders.RequiredHeaderValue));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Creating_a_token_still_needs_the_owner_s_session_and_a_fresh_sign_in()
    {
        await StartAsync(allow: true);

        var anonymous = await OwnerAsync(HttpMethod.Post, TokensPath, new { label = Label }, cookie: string.Empty);
        _clock.Advance(PastFreshness);
        var stale = await OwnerAsync(HttpMethod.Post, TokensPath, new { label = Label });
        var staleSwitch = await OwnerAsync(HttpMethod.Put, SettingsPath, new { enabled = true });

        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        stale.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        staleSwitch.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private async Task StartAsync(bool allow, bool allowedByConfiguration = true)
    {
        var settings = InternetModeApiTests.InternetSettings(_codeFile, null);
        settings[SpeechApiKeySetting] = SpeechKey;
        settings[AllowKey] = allow.ToString();
        settings[AllowedKey] = allowedByConfiguration.ToString();
        _settings = settings;
        _factory = AuditusApiFactory.StartOnUnixSocket(_socket, settings, services => services.AddSingleton<TimeProvider>(_clock));
        _client = UnixSocketHttp.Client(_socket, PublicHost);
        _client.DefaultRequestHeaders.Add(RequestGuardHeaders.RequiredHeaderName, RequestGuardHeaders.RequiredHeaderValue);
        _client.DefaultRequestHeaders.Add(ForwardedProto, Uri.UriSchemeHttps);
        _client.DefaultRequestHeaders.Add(ForwardedFor, OwnerAddress);
        _client.DefaultRequestHeaders.Add(RequestGuardHeaders.FetchSiteHeaderName, KcOriginRuleMiddleware.SameOriginValue);

        var setup = await InternetModeApiTests.SetupAsync(_client, File.ReadAllText(_codeFile).Trim());
        setup.StatusCode.ShouldBe(HttpStatusCode.OK);
        _cookie = setup.Headers.GetValues(HeaderNames.SetCookie)
            .Single(value => value.StartsWith(SessionCookie.InternetName, StringComparison.Ordinal))
            .Split(';')[0];
    }

    private async Task<string> StartWithTokenAsync()
    {
        await StartAsync(allow: true);
        (await OwnerAsync(HttpMethod.Put, SettingsPath, new { enabled = true })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var settings = await ReadSettingsAsync();
        settings.GetProperty("enabled").GetBoolean().ShouldBeTrue();
        settings.GetProperty("internetMode").GetBoolean().ShouldBeTrue();
        settings.GetProperty("sameMachineOnly").GetBoolean().ShouldBeTrue();

        var library = await OwnerAsync(HttpMethod.Get, LibrarySettingsPath, body: null);
        JsonDocument.Parse(await library.Content.ReadAsStringAsync()).RootElement.GetProperty("tokenPrefix").GetString()
            .ShouldBe(McpDefaults.ServerTokenPrefix);

        var created = await OwnerAsync(HttpMethod.Post, TokensPath, new { label = Label });
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var token = JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement.GetProperty("token").GetString()!;
        token.ShouldStartWith(McpDefaults.ServerTokenPrefix);
        return token;
    }

    /// <summary>A switch and a token that are already in the database, as a data folder moved from the local mode holds them.</summary>
    private async Task<string> StoreSwitchAndTokenAsync(string prefix = McpDefaults.ServerTokenPrefix)
    {
        await using var scope = _factory!.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<Auditus.Api.Application.Interfaces.IMcpSettingsRepository>()
            .SetEnabledAsync(true, _clock.GetUtcNow().UtcDateTime, CancellationToken.None);
        var generated = CogiArt.Common.Api.Mcp.Tokens.McpTokenGenerator.Generate(prefix);
        var database = scope.ServiceProvider.GetRequiredService<Auditus.Api.Infrastructure.Persistence.AuditusDbContext>();
        database.Add(new CogiArt.Common.Api.Mcp.Tokens.McpAccessToken
        {
            Id = Guid.NewGuid(),
            OwnerId = SingleRowIds.OwnerAccount,
            Label = Label,
            TokenHash = generated.Hash,
            DisplaySuffix = generated.DisplaySuffix,
            Scope = McpScopes.Masked,
            CreatedUtc = _clock.GetUtcNow().UtcDateTime,
            ExpiresUtc = _clock.GetUtcNow().UtcDateTime.AddDays(1),
        });
        await database.SaveChangesAsync();
        return generated.PlainKey;
    }

    private async Task<HttpResponseMessage> OwnerAsync(HttpMethod method, string path, object? body, string? cookie = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        var sent = cookie ?? _cookie;
        if (sent.Length > 0)
        {
            request.Headers.Add(HeaderNames.Cookie, sent);
        }

        return await _client!.SendAsync(request);
    }

    private async Task<JsonElement> ReadSettingsAsync()
    {
        var response = await OwnerAsync(HttpMethod.Get, SettingsPath, body: null);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
    }

    private static HttpRequestMessage McpRequest(string? token, string? forwardedFor, Uri? address = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, address ?? new Uri(McpPath, UriKind.Relative)) { Content = new StringContent("{}", Encoding.UTF8, "application/json") };
        if (forwardedFor is not null)
        {
            request.Headers.TryAddWithoutValidation(ForwardedFor, forwardedFor);
        }

        if (token is not null)
        {
            request.Headers.Add(HeaderNames.Authorization, $"Bearer {token}");
        }

        return request;
    }

    private Task<HttpResponseMessage> McpAsync(string? token, string? forwardedFor, params (string Name, string Value)[] headers) =>
        McpAsync(token, forwardedFor, McpPath, headers);

    /// <summary>The path is appended to the authority as text: a relative "//mcp" would name a host called mcp.</summary>
    private async Task<HttpResponseMessage> McpAsync(string? token, string? forwardedFor, string path, params (string Name, string Value)[] headers)
    {
        using var proxy = UnixSocketHttp.Client(_socket, PublicHost);
        var address = new Uri(proxy.BaseAddress!.GetLeftPart(UriPartial.Authority) + path);
        address.AbsolutePath.ShouldBe(path);
        using var request = McpRequest(token, forwardedFor, address);
        foreach (var (name, value) in headers)
        {
            request.Headers.TryAddWithoutValidation(name, value);
        }

        return await proxy.SendAsync(request);
    }

    private McpServerAccess ServerAccess() =>
        _factory!.Services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Mcp.ServerAccess;

    /// <summary>The library's 404 for a caller the server mode does not admit: it answers before any step of Auditus.</summary>
    private static async Task ShouldBeClosedAsync(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await response.Content.ReadAsByteArrayAsync()).ShouldBeEmpty();
    }

    private static async Task ShouldBeNotFoundAsync(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        (await response.Content.ReadAsByteArrayAsync()).ShouldBeEmpty();
    }

    private static async Task ShouldBeRefusedAsync(HttpResponseMessage response, string result)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("result").GetString().ShouldBe(result);
    }
}
