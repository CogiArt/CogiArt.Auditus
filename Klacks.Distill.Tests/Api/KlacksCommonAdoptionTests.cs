// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Klacks.Common.Api.Core;
using Klacks.Common.Api.Llm;
using Klacks.Common.Api.Speech;
using Klacks.Distill.Api.Application.Preferences;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Presentation.Hosting;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// Slice 1 of the Klacks.Common adoption (theme and UI language through the library). The database keeps the schema of the release
/// before it: no pending migration, no model change against the snapshot, and a preference row written the way the previous release wrote
/// it is read by the library unchanged, on a host whose start ran the library's model check (speech and LLM tables off, as Distill
/// switches both areas off). The composed host uses Distill's owner and its note-language hook, and the library registers no
/// speech or LLM service, no named HTTP client and no hosted service other than its model check.
/// </summary>
[TestFixture]
public class KlacksCommonAdoptionTests
{
    private const string PreferencesPath = "/api/preferences";
    private const string ThemePath = "/api/preferences/theme";
    private const string ThemeProperty = "theme";
    private const string LanguageProperty = "language";
    private const string Dimmed = "dimmed";
    private const string Blue = "blue";
    private const string Italian = "it";

    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = new DistillApiFactory();
        _client = await _factory.CreateSignedInClientAsync();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Test]
    public async Task Slice_one_needs_no_migration_and_changes_no_model()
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
    public void The_composed_host_uses_distills_owner_and_note_language_hook()
    {
        using var scope = _factory.Services.CreateScope();

        scope.ServiceProvider.GetRequiredService<ICurrentOwnerId>().ShouldBeOfType<DistillOwnerId>();
        scope.ServiceProvider.GetServices<ICurrentOwnerId>().Count().ShouldBe(1);
        scope.ServiceProvider.GetRequiredService<IUiLanguageChangedHook>().ShouldBeOfType<NoteLanguageFollowsUiLanguage>();
        scope.ServiceProvider.GetServices<IUiLanguageChangedHook>().Count().ShouldBe(1);
        _factory.Services.GetRequiredService<IOptions<KlacksCommonOptions>>().Value.Speech.Enabled.ShouldBeFalse();
        _factory.Services.GetRequiredService<IOptions<KlacksCommonOptions>>().Value.Llm.Enabled.ShouldBeFalse();
    }

    [Test]
    public void The_only_hosted_service_of_the_library_is_its_model_check()
    {
        _factory.Services.GetServices<IHostedService>()
            .Where(service => service.GetType().Assembly == typeof(KlacksCommonOptions).Assembly)
            .Select(service => service.GetType())
            .ShouldBe([typeof(KlacksCommonModelCheckService<DistillDbContext>)]);
    }

    [Test]
    public void The_library_registers_no_named_http_client_and_no_speech_or_llm_service()
    {
        var services = new ServiceCollection().AddDistillKlacksCommon();
        string[] areas = [typeof(KcSpeechOptions).Namespace!, typeof(KcLlmOptions).Namespace!];

        services.Where(descriptor => descriptor.ServiceType == typeof(IConfigureOptions<HttpClientFactoryOptions>)).ShouldBeEmpty();
        services.Select(descriptor => descriptor.ServiceType.Namespace ?? string.Empty)
            .Concat(services.Select(descriptor => descriptor.ImplementationType?.Namespace ?? string.Empty))
            .Where(name => areas.Any(area => name.StartsWith(area, StringComparison.Ordinal)))
            .ShouldBeEmpty();
    }
}
