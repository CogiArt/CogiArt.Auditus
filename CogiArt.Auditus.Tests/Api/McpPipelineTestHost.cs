// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Assistant.Skills;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Mcp;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Domain.Services.Assistant.Pseudonymization;
using CogiArt.Auditus.Api.Presentation.Mcp;
using CogiArt.Auditus.Tests.Infrastructure;
using CogiArt.Auditus.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ModelContextProtocol.Client;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The whole application on real Kestrel over the test database (<see cref="AuditusApiFactory"/>), so every MCP request runs through
/// Auditus' request guard and <see cref="McpGateMiddleware"/>, the library's token sign-in with its failure brake, its route gate with
/// the call limits and its tool dispatcher, and Auditus' tools, audit filters and resources, from a real loopback address. The tokens
/// are rows of the library's table (<see cref="McpTestTokenStore"/>; the owner they belong to is created by signing in once, see
/// <see cref="Owner"/>). Stand-ins the test controls: the main switch (<see cref="Settings"/>, off after every reset), the call log
/// (<see cref="CallLog"/>, in memory unless <c>realCallLog</c>), the masking dictionary (<see cref="DictionarySource"/>), the clock
/// (<see cref="Clock"/>) and, when given, the assistant's skills (test doubles behind the real catalogue) and the call limits.
/// <see cref="Client"/> is a plain HTTP client without any default header, like an external MCP client. One host serves a fixture;
/// <see cref="ResetAsync"/> empties the database tables and moves the clock past every window of the brake and the call limits.
/// </summary>
internal sealed class McpPipelineTestHost : IAsyncDisposable
{
    internal const string JsonMediaType = "application/json";
    internal const string ModernProtocolVersion = "2026-07-28";
    internal const string LegacyProtocolVersion = "2025-06-18";
    internal const string McpPath = "/mcp";

    private static readonly DateTimeOffset Start = new(2026, 12, 3, 9, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan PastEveryWindow = TimeSpan.FromMinutes(2);

    private static readonly Dictionary<string, string?> TraceLogging = new()
    {
        ["Logging:LogLevel:Default"] = "Trace",
        ["Logging:LogLevel:Microsoft.EntityFrameworkCore"] = "Warning",
    };

    private readonly AuditusApiFactory _factory;

    private McpPipelineTestHost(
        AuditusApiFactory factory, SwitchableMcpSettingsReader settings, AdjustableTimeProvider clock, InMemoryMcpCallLog callLog,
        FixedPseudonymDictionarySource dictionarySource, HttpClient owner)
    {
        _factory = factory;
        Settings = settings;
        Clock = clock;
        CallLog = callLog;
        DictionarySource = dictionarySource;
        Owner = owner;
        BaseAddress = new Uri(factory.KestrelAddresses.First());
        Client = new HttpClient { BaseAddress = BaseAddress };
    }

    internal SwitchableMcpSettingsReader Settings { get; }

    internal McpTestTokenStore Tokens { get; } = new();

    internal AdjustableTimeProvider Clock { get; }

    internal LogCapture Logs => _factory.Logs;

    internal InMemoryMcpCallLog CallLog { get; }

    internal FixedPseudonymDictionarySource DictionarySource { get; }

    /// <summary>A guarded client signed in as the owner (the owner routes of the token card).</summary>
    internal HttpClient Owner { get; }

    internal HttpClient Client { get; }

    internal Uri BaseAddress { get; }

    internal IServiceProvider Services => _factory.Services;

    internal DateTime NowUtc => Clock.GetUtcNow().UtcDateTime;

    /// <param name="allowedByConfiguration">The installation's hard switch <c>Auditus:Mcp:Allowed</c></param>
    /// <param name="allowedOrigins">The origins of <c>Auditus:Mcp:AllowedOrigins</c></param>
    /// <param name="skills">The assistant's skills; the application's own when null</param>
    /// <param name="limits">The wait and run limits of a tool call; the defaults when null</param>
    /// <param name="dictionary">The masking dictionary; empty when null</param>
    /// <param name="realCallLog">Keeps the application's call log in the database instead of the in-memory one</param>
    /// <param name="uiRootPath">A folder with a built UI; none when null</param>
    internal static async Task<McpPipelineTestHost> StartAsync(
        bool allowedByConfiguration = true,
        string[]? allowedOrigins = null,
        IEnumerable<IAssistantSkill>? skills = null,
        McpCallLimits? limits = null,
        PseudonymDictionary? dictionary = null,
        bool realCallLog = false,
        string? uiRootPath = null)
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.EndSessionsAsync();
        var settings = new SwitchableMcpSettingsReader();
        var clock = new AdjustableTimeProvider(Start);
        var callLog = new InMemoryMcpCallLog();
        var dictionarySource = new FixedPseudonymDictionarySource(dictionary ?? PseudonymDictionary.Empty);
        var skillList = skills?.ToList();

        var factory = AuditusApiFactory.StartOnKestrel(
            services =>
            {
                services.AddSingleton<TimeProvider>(clock);
                services.Configure<McpOptions>(options =>
                {
                    options.Allowed = allowedByConfiguration;
                    options.AllowedOrigins = allowedOrigins ?? [];
                });
                services.RemoveAll<IMcpSettingsReader>();
                services.AddSingleton<IMcpSettingsReader>(settings);
                if (!realCallLog)
                {
                    services.RemoveAll<IMcpCallLogRepository>();
                    services.AddSingleton<IMcpCallLogRepository>(callLog);
                }

                services.RemoveAll<IPseudonymDictionarySource>();
                services.AddSingleton<IPseudonymDictionarySource>(dictionarySource);
                if (skillList is not null)
                {
                    services.RemoveAll<IAssistantSkill>();
                    foreach (var skill in skillList)
                    {
                        services.AddSingleton(skill);
                    }
                }

                if (limits is not null)
                {
                    services.RemoveAll<McpCallLimits>();
                    services.AddSingleton(limits);
                }
            },
            uiRootPath: uiRootPath,
            settings: TraceLogging);
        var owner = await factory.CreateSignedInClientAsync();
        return new McpPipelineTestHost(factory, settings, clock, callLog, dictionarySource, owner);
    }

    /// <summary>
    /// Empties the database tables (tokens, call log, switch), switches MCP off, clears the in-memory call log and the captured log lines,
    /// lets the dictionary work again and moves the clock past the windows of the failure brake and the call limits.
    /// </summary>
    internal async Task ResetAsync()
    {
        await TestDatabase.ResetAsync();
        Clock.Advance(PastEveryWindow);
        Settings.Enabled = false;
        CallLog.Clear();
        DictionarySource.Failing = false;
        Logs.Clear();
    }

    internal static StringContent JsonBody(string json = "{}") => new(json, System.Text.Encoding.UTF8, JsonMediaType);

    internal async Task<McpClient> ConnectAsync(string plainKey, string? protocolVersion = ModernProtocolVersion)
    {
        var transport = new HttpClientTransport(
            new HttpClientTransportOptions
            {
                Endpoint = new Uri(BaseAddress, McpPath),
                TransportMode = HttpTransportMode.StreamableHttp,
                AdditionalHeaders = new Dictionary<string, string> { ["Authorization"] = $"Bearer {plainKey}" },
            },
            Client,
            ownsHttpClient: false);
        return await McpClient.CreateAsync(transport, new McpClientOptions { ProtocolVersion = protocolVersion });
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        Owner.Dispose();
        await _factory.DisposeAsync();
    }
}
