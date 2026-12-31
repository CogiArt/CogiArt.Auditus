// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Llm;
using CogiArt.Common.Api.Llm.Usage;
using CogiArt.Common.Api.Speech;
using CogiArt.Common.Api.Speech.Install;
using CogiArt.Auditus.Api.Application.Preferences;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Auditus.Api.Presentation.Hosting;
using CogiArt.Auditus.Tests.Infrastructure;
using CogiArt.Auditus.Tests.Integration;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// Slices 1 and 2 of the CogiArt.Common adoption (theme and UI language, then the speech area, through the library). The database keeps
/// the schema of the release before them: no pending migration, no model change against the snapshot, and a preference row written the
/// way the previous release wrote it is read by the library unchanged, on a host whose start ran the library's model check (speech tables
/// on, LLM tables off). The composed host uses Auditus' owner and its note-language hook; the library registers no LLM service, and of
/// the speech area only the two named clients for the own speech service and its hosted model installer besides its model check (the
/// test host takes the installer out, so no test reaches a speech service); since the MCP move the MCP area too, with its three hosted
/// services (job stop, token cleanup, tool check); the hosting area its start check, which in Auditus' local mode with every local step switched off refuses nothing (<c>CogiArtCommonHostingAdoptionTests</c>),
/// the publisher of the instance secret, which has nothing to do because Auditus maps no instance proof, and the state file of an app on
/// the owner's computer, which does nothing because Auditus sets no <c>LocalApp.Name</c>; the shared sign-in its two clients to the other
/// app and the service that delivers what that app did not take yet.
/// </summary>
[TestFixture]
public class CogiArtCommonAdoptionTests
{
    private const string PreferencesPath = "/api/preferences";
    private const string RetentionLoadService = "ConversationRetentionLoadService";
    private const string RetentionRefreshService = "ConversationRetentionRefreshService";
    private const string InstanceSecretPublisherService = "KcInstanceSecretPublisher";
    private const string LocalAppStateService = "LocalAppStateStartupService";
    private const string McpJobStopService = "McpJobStopService";
    private const string McpTokenCleanupService = "McpTokenCleanupService";
    private const string McpToolCheckService = "McpToolCheckService";
    private const string ThemePath = "/api/preferences/theme";
    private const string ThemeProperty = "theme";
    private const string LanguageProperty = "language";
    private const string Dimmed = "dimmed";
    private const string Blue = "blue";
    private const string Italian = "it";
    private const string LibraryUsageTodayRoute = "api/llm/usage/today";

    private AuditusApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = new AuditusApiFactory();
        _client = await _factory.CreateSignedInClientAsync();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Test]
    public async Task The_adoption_needs_no_migration_and_changes_no_model()
    {
        await using var context = TestDatabase.CreateContext();

        (await context.Database.GetPendingMigrationsAsync()).ShouldBeEmpty();
        context.Database.HasPendingModelChanges().ShouldBeFalse();
    }

    [Test]
    public async Task A_row_the_previous_release_wrote_is_read_and_changed_in_the_same_columns()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await context.Database.ExecuteSqlRawAsync("DELETE FROM owner_preference");
            await context.Database.ExecuteSqlAsync(
                $"INSERT INTO owner_preference (owner_id, theme, ui_language, updated_utc) VALUES ({SingleRowIds.OwnerAccount}, {Dimmed}, {Italian}, now())");
        }

        var stored = await _client.GetFromJsonAsync<JsonElement>(PreferencesPath);
        stored.GetProperty(ThemeProperty).GetString().ShouldBe(Dimmed);
        stored.GetProperty(LanguageProperty).GetString().ShouldBe(Italian);

        (await _client.PutAsJsonAsync(ThemePath, new { theme = Blue })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await using var check = TestDatabase.CreateContext();
        (await check.Database.SqlQuery<string>($"SELECT theme AS \"Value\" FROM owner_preference WHERE owner_id = {SingleRowIds.OwnerAccount}")
            .SingleAsync()).ShouldBe(Blue);
        (await check.Database.SqlQuery<string>($"SELECT ui_language AS \"Value\" FROM owner_preference WHERE owner_id = {SingleRowIds.OwnerAccount}")
            .SingleAsync()).ShouldBe(Italian);
    }

    [Test]
    public void The_composed_host_uses_auditus_owner_and_note_language_hook()
    {
        using var scope = _factory.Services.CreateScope();

        scope.ServiceProvider.GetRequiredService<ICurrentOwnerId>().ShouldBeOfType<AuditusOwnerId>();
        scope.ServiceProvider.GetServices<ICurrentOwnerId>().Count().ShouldBe(1);
        scope.ServiceProvider.GetRequiredService<IUiLanguageChangedHook>().ShouldBeOfType<NoteLanguageFollowsUiLanguage>();
        scope.ServiceProvider.GetServices<IUiLanguageChangedHook>().Count().ShouldBe(1);
        _factory.Services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Speech.Enabled.ShouldBeTrue();
        _factory.Services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Llm.Enabled.ShouldBeFalse();
    }

    [Test]
    public void The_only_hosted_services_of_the_library_are_its_model_check_its_hosting_start_check_its_instance_secret_publisher_its_local_app_state_the_three_of_the_mcp_area_the_delivery_of_the_shared_sign_in_and_the_two_of_the_conversation_retention()
    {
        _factory.Services.GetServices<IHostedService>()
            .Where(service => service.GetType().Assembly == typeof(CogiArtCommonOptions).Assembly)
            .Select(service => service.GetType().Name)
            .ShouldBe(
                [typeof(CogiArtCommonModelCheckService<AuditusDbContext>).Name, nameof(KcHostingStartCheckService), InstanceSecretPublisherService,
                    LocalAppStateService, McpJobStopService, McpTokenCleanupService, McpToolCheckService, nameof(SignInDeliveryService),
                    RetentionLoadService, RetentionRefreshService],
                ignoreOrder: true);
    }

    [Test]
    public async Task Auditus_counts_model_calls_itself_and_leaves_the_daily_count_of_the_library_off()
    {
        await using var context = TestDatabase.CreateContext();
        var routes = _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Select(endpoint => endpoint.RoutePattern.RawText?.Trim('/'))
            .ToList();

        _factory.Services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Llm.CountDailyUsage.ShouldBeFalse();
        context.Model.FindEntityType(typeof(LlmDailyUsage)).ShouldBeNull();
        routes.ShouldNotBeEmpty();
        routes.ShouldNotContain(LibraryUsageTodayRoute);
    }

    [Test]
    public void Auditus_offers_no_instance_ping()
    {
        var routes = _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Select(endpoint => endpoint.RoutePattern.RawText?.Trim('/'))
            .ToList();

        routes.ShouldNotBeEmpty();
        routes.ShouldNotContain(KcInstanceProofEndpoints.PingRoute);
    }

    [Test]
    public void The_library_registers_only_the_speech_and_sign_in_clients_its_installer_the_mcp_area_and_no_llm_service()
    {
        var services = new ServiceCollection().AddAuditusCogiArtCommon(new ConfigurationBuilder().Build());
        var llmArea = typeof(KcLlmOptions).Namespace!;

        services.Where(descriptor => descriptor.ServiceType == typeof(IConfigureOptions<HttpClientFactoryOptions>))
            .Select(descriptor => descriptor.ImplementationInstance)
            .OfType<ConfigureNamedOptions<HttpClientFactoryOptions>>()
            .Select(options => options.Name)
            .Distinct()
            .Order(StringComparer.Ordinal)
            .ShouldBe(
                [AppLinkHttpClientNames.Source, AppLinkHttpClientNames.SourceOfThisServer, SpeechClientNames.LocalCleanup, SpeechClientNames.LocalStt],
                ignoreOrder: true);
        services.Where(descriptor => descriptor.ServiceType == typeof(IHostedService))
            .Select(descriptor => descriptor.ImplementationType)
            .OfType<Type>()
            .Where(type => type.Assembly == typeof(CogiArtCommonOptions).Assembly)
            .Select(type => type.Name)
            .ShouldBe(
                [typeof(CogiArtCommonModelCheckService<AuditusDbContext>).Name, nameof(SpeechModelInstallService), nameof(KcHostingStartCheckService),
                    LocalAppStateService, McpJobStopService, McpToolCheckService, nameof(SignInDeliveryService),
                    RetentionLoadService, RetentionRefreshService],
                ignoreOrder: true);
        services.Select(descriptor => descriptor.ServiceType.Namespace ?? string.Empty)
            .Concat(services.Select(descriptor => descriptor.ImplementationType?.Namespace ?? string.Empty))
            .Where(name => name.StartsWith(llmArea, StringComparison.Ordinal))
            .ShouldBeEmpty();
    }
}
