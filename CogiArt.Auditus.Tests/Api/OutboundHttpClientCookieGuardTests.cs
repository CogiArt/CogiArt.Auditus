// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.Llm.Clients;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Infrastructure.ChannelPlugins;
using CogiArt.Auditus.Api.Infrastructure.Discourse;
using CogiArt.Auditus.Api.Infrastructure.DiscourseAuthorisation;
using CogiArt.Auditus.Api.Infrastructure.Graph;
using CogiArt.Auditus.Api.Infrastructure.HackerNews;
using CogiArt.Auditus.Api.Infrastructure.Identity;
using CogiArt.Auditus.Api.Infrastructure.Llm;
using CogiArt.Auditus.Api.Infrastructure.Mastodon;
using CogiArt.Auditus.Api.Infrastructure.Misskey;
using CogiArt.Auditus.Api.Infrastructure.OwnerNotifications;
using CogiArt.Auditus.Api.Infrastructure.Slack;
using CogiArt.Auditus.Api.Presentation.Hosting;
using CogiArt.Auditus.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// No outbound HTTP client of the application keeps a cookie jar: a cookie set by a provider's answer (an LLM endpoint, a mail or chat
/// service, the speech service) would otherwise be sent back on every later request of that client. The test starts the real
/// application with every primary handler as registered (no throwing stand-in), resolves the handler of every named client the
/// container knows, in the local and in the internet mode (the stored-endpoint handler differs between them), and fails for a primary
/// handler that allows cookies. No request is sent. The names come from the container's named options, so a client registered with a
/// name alone and no configuration is not seen; <see cref="KnownClientNames"/> must therefore all be found.
/// </summary>
[TestFixture]
public class OutboundHttpClientCookieGuardTests
{
    private const string BareClientName = "bare-client";
    private const string TrustedProxyNetwork = "172.30.0.0/24";

    private static readonly TimeSpan BareClientTimeout = TimeSpan.FromSeconds(30);

    private static readonly string[] KnownClientNames =
    [
        LlmProviderFactory.HttpClientName,
        LlmModelEndpointClient.HttpClientName,
        ProviderWebSearchClient.HttpClientName,
        ProviderConnectivityProbe.HttpClientName,
        LlmHttpClientNames.CloudStt,
        MicrosoftIdentityConstants.HttpClientName,
        GraphApiConstants.HttpClientName,
        SlackApiConstants.HttpClientName,
        MastodonApiConstants.HttpClientName,
        HackerNewsApiConstants.HttpClientName,
        DiscourseApiConstants.HttpClientName,
        DiscourseAuthorisationConstants.HttpClientName,
        MisskeyApiConstants.HttpClientName,
        ChannelPluginHttpConstants.HttpClientName,
        SignalHelperInstallDefaults.HttpClientName,
        TelegramBotApiContract.HttpClientName,
        CommonSpeechHttpClients.LocalStt,
        CommonSpeechHttpClients.LocalCleanup,
        AppLinkHttpClientNames.Source,
        AppLinkHttpClientNames.SourceOfThisServer,
    ];

    private string _folder = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _folder = Path.Combine(Path.GetTempPath(), $"auditus-cookie-guard-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_folder);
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
    public async Task No_client_of_the_local_mode_keeps_cookies()
    {
        await using var factory = new AuditusApiFactory(realHttpClients: true);

        KnownClientNames.ShouldBeSubsetOf(ClientNames(factory.Services));
        ClientsThatAllowCookies(factory.Services).ShouldBeEmpty();
    }

    [Test]
    public async Task No_client_of_the_internet_mode_keeps_cookies()
    {
        var settings = InternetModeApiTests.InternetSettings(Path.Combine(_folder, SetupCodeRules.FileName), TrustedProxyNetwork);
        await using var factory = new AuditusApiFactory(realHttpClients: true, settings: settings);

        KnownClientNames.ShouldBeSubsetOf(ClientNames(factory.Services));
        ClientsThatAllowCookies(factory.Services).ShouldBeEmpty();
    }

    [Test]
    public void The_guard_detects_a_client_with_the_default_handler()
    {
        var services = new ServiceCollection();
        services.AddHttpClient(BareClientName, client => client.Timeout = BareClientTimeout);
        using var provider = services.BuildServiceProvider();

        ClientsThatAllowCookies(provider).ShouldBe([BareClientName]);
    }

    private static List<string> ClientsThatAllowCookies(IServiceProvider services)
    {
        var handlers = services.GetRequiredService<IHttpMessageHandlerFactory>();
        return ClientNames(services).Where(name => AllowsCookies(handlers.CreateHandler(name))).ToList();
    }

    private static List<string> ClientNames(IServiceProvider services) =>
        services.GetServices<IConfigureOptions<HttpClientFactoryOptions>>()
            .OfType<ConfigureNamedOptions<HttpClientFactoryOptions>>()
            .Select(options => options.Name)
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToList();

    private static bool AllowsCookies(HttpMessageHandler handler)
    {
        while (handler is DelegatingHandler delegating)
        {
            handler = delegating.InnerHandler!;
        }

        return handler switch
        {
            SocketsHttpHandler sockets => sockets.UseCookies,
            HttpClientHandler client => client.UseCookies,
            _ => throw new InvalidOperationException($"Unexpected primary handler {handler.GetType().Name}."),
        };
    }
}
