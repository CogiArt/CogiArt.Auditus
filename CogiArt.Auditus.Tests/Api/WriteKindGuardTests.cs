// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Presentation.Constants;
using CogiArt.Auditus.Api.Presentation.Hosting;
using CogiArt.Auditus.Tests.Architecture;
using CogiArt.Auditus.Tests.Integration;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// Every writing route states its kind (<see cref="KcWriteKind"/>), and every place that can answer outside the routes is on the list
/// below, each looked at once: the UI steps answer 404 for an unusual API path and serve files, the forwarding of <c>localhost</c>
/// redirects, the headers, the request guard and the MCP gate only add or refuse. The <c>Map</c> calls under <c>Infrastructure</c>
/// turn answers of other services into models and are no pipeline steps. A new route or place fails here. The host has a UI folder, so the fallback to the index page is part of
/// the check.
/// </summary>
[TestFixture]
[NonParallelizable]
public class WriteKindGuardTests
{
    private const string FrameOrigin = "https://apps.example.org";

    private static readonly string[] PipelineSteps =
    [
        "Infrastructure/Mail/ImapConnectionTester.cs: Map",
        "Infrastructure/Mail/ImapMessageCollector.cs: Map",
        "Infrastructure/Mail/ImapStoredMessageLookup.cs: Map",
        "Infrastructure/Mastodon/MastodonApiClient.cs: Map",
        "Infrastructure/Mastodon/MastodonApiClient.cs: Map",
        "Infrastructure/Misskey/MisskeyApiClient.cs: Map",
        "Infrastructure/OwnerNotifications/TelegramBotNotificationChannel.cs: Map",
        "Infrastructure/Telegram/WTelegramConnection.cs: Map",
        "Presentation/Hosting/UiHostingSetup.cs: Run",
        "Presentation/Hosting/UiHostingSetup.cs: UseWhen",
        "Presentation/Hosting/UiHostingSetup.cs: UseWhen",
        "Program.cs: UseMiddleware<CanonicalLocalHostMiddleware>",
        "Program.cs: UseMiddleware<McpGateMiddleware>",
        "Program.cs: UseMiddleware<RequestGuardMiddleware>",
        "Program.cs: UseMiddleware<SecurityHeadersMiddleware>",
    ];

    [Test]
    public async Task Every_writing_route_states_its_kind()
    {
        await TestDatabase.ResetAsync();
        var uiRoot = Path.Combine(Path.GetTempPath(), $"auditus-kinds-ui-{Guid.NewGuid():N}");
        Directory.CreateDirectory(uiRoot);
        await File.WriteAllTextAsync(Path.Combine(uiRoot, UiHosting.IndexFile), "<html></html>");
        using var factory = new AuditusApiFactory(uiRootPath: uiRoot);

        KcWriteKinds.Unclassified(factory.Services.GetRequiredService<EndpointDataSource>().Endpoints).ShouldBeEmpty();
    }

    [Test]
    public void Every_step_outside_the_routes_is_known() =>
        KcPipelineSteps.In(RepositoryPaths.ApiRoot()).ShouldBe(PipelineSteps);

    [Test]
    public async Task The_origins_of_a_shared_page_come_from_the_configuration_and_are_none_by_default()
    {
        await TestDatabase.ResetAsync();
        using var plain = new AuditusApiFactory();
        using var shared = new AuditusApiFactory(
            settings: new Dictionary<string, string?> { [AuditusHostingProfile.FrameOriginsKey + ":0"] = $" {FrameOrigin} " });

        OriginsOf(plain).ShouldBeEmpty();
        OriginsOf(shared).ShouldBe([FrameOrigin]);
    }

    private static IReadOnlyList<string> OriginsOf(AuditusApiFactory factory) =>
        factory.Services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Hosting.FrameOrigins;
}
