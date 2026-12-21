// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.Mcp;
using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Auditus.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The MCP management routes on the real server: the token routes and the settings route are the library's (<c>api/mcp/</c>), the main
/// switch is Auditus' (<c>api/mcp-access</c>). A token is created once with its string (masked by default, unmasked only with the
/// owner's confirmation), the list never shows the string or the hash and carries the state and the call count of Auditus' call log, a
/// revocation is stored and kept in the list, every refusal names its key, the settings name Auditus' scopes, the scope that needs a
/// confirmation and the window of the call count, the main switch is off until the owner turns it on and cannot be turned on when the
/// configuration forbids MCP, and every route needs the owner's session (a bearer header alone is not enough) and a write needs the
/// guard header.
/// </summary>
[TestFixture]
public class McpTokensApiTests
{
    private const string TokensPath = "/api/mcp/tokens";
    private const string SettingsPath = "/api/mcp/settings";
    private const string SwitchPath = "/api/mcp-access";
    private const string Label = "Claude on my laptop";
    private const string CodeProperty = "result";
    private const string TokenProperty = "token";
    private const string ErrorsProperty = "errors";
    private const int LabelTooLong = FieldLimits.McpLabelLength + 1;
    private const int CallsSeeded = 3;
    private const int LifetimeToleranceSeconds = 60;
    private const int HashLength = 64;
    private const int SuffixLength = 4;

    private AuditusApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = AuditusApiFactory.StartOnKestrel();
        _client = await _factory.CreateSignedInClientAsync();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _factory.Logs.Clear();
    }

    [Test]
    public async Task A_created_token_answers_201_with_the_string_once_masked_by_default_and_a_lifetime_of_ninety_days()
    {
        var response = await _client.PostAsJsonAsync(TokensPath, new { label = Label });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        var plainKey = body.GetProperty(TokenProperty).GetString()!;
        plainKey.ShouldStartWith(McpDefaults.TokenPrefix);
        body.GetProperty("prefix").GetString().ShouldBe(McpDefaults.TokenPrefix);
        body.GetProperty("displaySuffix").GetString().ShouldBe(plainKey[^SuffixLength..]);
        body.GetProperty("label").GetString().ShouldBe(Label);
        body.GetProperty("scope").GetString().ShouldBe(McpScopes.Masked);
        var created = body.GetProperty("createdUtc").GetDateTime();
        body.GetProperty("expiresUtc").GetDateTime()
            .ShouldBe(created.AddDays(KcMcpOptions.DefaultTokenLifetimeDays), TimeSpan.FromSeconds(LifetimeToleranceSeconds));
    }

    [Test]
    public async Task The_database_holds_the_hash_and_never_the_string()
    {
        var plainKey = await CreateAsync();

        await using var context = TestDatabase.CreateContext();
        var stored = await context.Set<McpAccessToken>().AsNoTracking().SingleAsync();
        stored.TokenHash.ShouldNotBe(plainKey);
        stored.TokenHash.ShouldBe(McpTokenGenerator.Hash(plainKey));
        stored.TokenHash.Length.ShouldBe(HashLength);
        stored.DisplaySuffix.ShouldBe(plainKey[^SuffixLength..]);
        stored.Scope.ShouldBe(McpScopes.Masked);
        stored.OwnerId.ShouldBe(SingleRowIds.OwnerAccount);
    }

    [TestCase("")]
    [TestCase("   ")]
    [TestCase("bad\tlabel")]
    public async Task A_label_that_is_empty_or_holds_a_control_character_is_400_with_the_key_label(string label)
    {
        var response = await _client.PostAsJsonAsync(TokensPath, new { label });

        await ShouldBeInvalidAsync(response, "Label");
    }

    [Test]
    public async Task A_label_over_sixty_characters_is_400_with_the_key_label()
    {
        var response = await _client.PostAsJsonAsync(TokensPath, new { label = new string('a', LabelTooLong) });

        await ShouldBeInvalidAsync(response, "Label");
    }

    [Test]
    public async Task A_scope_auditus_does_not_declare_is_400_with_the_key_scope()
    {
        var response = await _client.PostAsJsonAsync(TokensPath, new { label = Label, scope = "write" });

        await ShouldBeInvalidAsync(response, "Scope");
    }

    [Test]
    public async Task An_unmasked_token_needs_the_confirmation_and_is_created_with_it()
    {
        var refused = await _client.PostAsJsonAsync(TokensPath, new { label = Label, scope = McpScopes.Unmasked });
        var unconfirmed = await _client.PostAsJsonAsync(TokensPath, new { label = Label, scope = McpScopes.Unmasked, confirmed = false });
        var confirmed = await _client.PostAsJsonAsync(TokensPath, new { label = Label, scope = McpScopes.Unmasked, confirmed = true });

        await ShouldBeInvalidAsync(refused, "Confirmation");
        await ShouldBeInvalidAsync(unconfirmed, "Confirmation");
        confirmed.StatusCode.ShouldBe(HttpStatusCode.Created);
        JsonDocument.Parse(await confirmed.Content.ReadAsStringAsync()).RootElement.GetProperty("scope").GetString().ShouldBe(McpScopes.Unmasked);
        await using var context = TestDatabase.CreateContext();
        (await context.Set<McpAccessToken>().AsNoTracking().SingleAsync()).Scope.ShouldBe(McpScopes.Unmasked);
    }

    [Test]
    public async Task The_eleventh_active_token_is_409()
    {
        for (var index = 0; index < KcMcpOptions.DefaultMaxActiveTokensPerOwner; index++)
        {
            await CreateAsync();
        }

        var response = await _client.PostAsJsonAsync(TokensPath, new { label = Label });

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await response.Content.ReadAsStringAsync()).ShouldNotContain(McpDefaults.TokenPrefix);
    }

    [Test]
    public async Task A_revoked_token_no_longer_counts_toward_the_limit()
    {
        for (var index = 0; index < KcMcpOptions.DefaultMaxActiveTokensPerOwner; index++)
        {
            await CreateAsync();
        }

        Guid firstId;
        await using (var context = TestDatabase.CreateContext())
        {
            firstId = (await context.Set<McpAccessToken>().AsNoTracking().OrderBy(token => token.CreatedUtc).FirstAsync()).Id;
        }

        (await _client.DeleteAsync($"{TokensPath}/{firstId}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await _client.PostAsJsonAsync(TokensPath, new { label = Label })).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Test]
    public async Task The_list_shows_state_and_the_call_count_of_the_call_log_but_never_the_string_or_the_hash()
    {
        var plainKey = await CreateAsync();
        var otherKey = await CreateAsync();
        Guid firstId;
        await using (var context = TestDatabase.CreateContext())
        {
            firstId = (await context.Set<McpAccessToken>().AsNoTracking().OrderBy(token => token.CreatedUtc).FirstAsync()).Id;
            await SeedCallsAsync(context, firstId, CallsSeeded, DateTime.UtcNow);
            await SeedCallsAsync(context, firstId, 1, DateTime.UtcNow.AddDays(-(McpDefaults.CallCountWindowDays + 1)));
        }

        var all = await _client.GetStringAsync(TokensPath);

        var list = JsonDocument.Parse(all).RootElement;
        list.GetArrayLength().ShouldBe(2);
        list.EnumerateArray().Single(token => token.GetProperty("id").GetGuid() == firstId).GetProperty("callCount").GetInt32().ShouldBe(CallsSeeded);
        list.EnumerateArray().Single(token => token.GetProperty("id").GetGuid() != firstId).GetProperty("callCount").GetInt32().ShouldBe(0);
        list.EnumerateArray().Select(token => token.GetProperty("state").GetString()).ShouldAllBe(state => state == nameof(McpTokenState.Active));
        list.EnumerateArray().Any(token => token.TryGetProperty(TokenProperty, out var _)).ShouldBeFalse();
        all.ShouldNotContain(McpTokenGenerator.Hash(plainKey));
        all.ShouldNotContain(McpTokenGenerator.Hash(otherKey));
        SecretLeakScan.FindLeak([("plain key", plainKey), ("plain key", otherKey)], [], [all], _factory.Logs.Entries).ShouldBeNull();
    }

    [Test]
    public async Task A_revoked_token_is_204_stays_in_the_list_as_revoked_and_a_second_revocation_is_204_too()
    {
        await CreateAsync();
        Guid id;
        await using (var context = TestDatabase.CreateContext())
        {
            id = (await context.Set<McpAccessToken>().AsNoTracking().SingleAsync()).Id;
        }

        (await _client.DeleteAsync($"{TokensPath}/{id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _client.DeleteAsync($"{TokensPath}/{id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var list = JsonDocument.Parse(await _client.GetStringAsync(TokensPath)).RootElement;
        list.GetArrayLength().ShouldBe(1);
        list[0].GetProperty("state").GetString().ShouldBe(nameof(McpTokenState.Revoked));
        list[0].GetProperty("revokedUtc").ValueKind.ShouldNotBe(JsonValueKind.Null);
    }

    [Test]
    public async Task Revoking_an_unknown_id_is_404()
    {
        (await _client.DeleteAsync($"{TokensPath}/{Guid.NewGuid()}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task The_library_settings_name_auditus_scopes_the_confirmation_and_the_call_count_window()
    {
        var settings = JsonDocument.Parse(await _client.GetStringAsync(SettingsPath)).RootElement;

        settings.GetProperty("route").GetString().ShouldBe("/mcp");
        settings.GetProperty("serverName").GetString().ShouldBe(McpDefaults.ServerName);
        settings.GetProperty("tokenPrefix").GetString().ShouldBe(McpDefaults.TokenPrefix);
        settings.GetProperty("scopes").EnumerateArray().Select(scope => scope.GetString()).ShouldBe([McpScopes.Masked, McpScopes.Unmasked]);
        settings.GetProperty("defaultScope").GetString().ShouldBe(McpScopes.Masked);
        settings.GetProperty("confirmScopes").EnumerateArray().Select(scope => scope.GetString()).ShouldBe([McpScopes.Unmasked]);
        settings.GetProperty("callCountWindowDays").GetInt32().ShouldBe(McpDefaults.CallCountWindowDays);
        settings.GetProperty("tokenLifetimeDays").GetInt32().ShouldBe(KcMcpOptions.DefaultTokenLifetimeDays);
        settings.GetProperty("maxActiveTokensPerOwner").GetInt32().ShouldBe(KcMcpOptions.DefaultMaxActiveTokensPerOwner);
        settings.TryGetProperty("enabled", out _).ShouldBeFalse();
    }

    [Test]
    public async Task The_main_switch_is_off_until_it_is_turned_on_and_can_be_turned_off_again()
    {
        (await ReadSwitchAsync()).GetProperty("enabled").GetBoolean().ShouldBeFalse();

        (await _client.PutAsJsonAsync(SwitchPath, new { enabled = true })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var on = await ReadSwitchAsync();
        on.GetProperty("enabled").GetBoolean().ShouldBeTrue();
        on.GetProperty("allowedByConfiguration").GetBoolean().ShouldBeTrue();

        (await _client.PutAsJsonAsync(SwitchPath, new { enabled = false })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await ReadSwitchAsync()).GetProperty("enabled").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task With_the_configuration_hard_off_the_switch_cannot_be_turned_on()
    {
        using var restricted = AuditusApiFactory.StartOnKestrel(services => services.Configure<McpOptions>(options => options.Allowed = false));
        using var client = await restricted.CreateSignedInClientAsync();

        var response = await client.PutAsJsonAsync(SwitchPath, new { enabled = true });

        await ShouldBeRefusedAsync(response, HttpStatusCode.Conflict, nameof(UpdateMcpSettingsResult.DisabledByConfiguration));
        var settings = JsonDocument.Parse(await client.GetStringAsync(SwitchPath)).RootElement;
        settings.GetProperty("enabled").GetBoolean().ShouldBeFalse();
        settings.GetProperty("allowedByConfiguration").GetBoolean().ShouldBeFalse();
        await using var context = TestDatabase.CreateContext();
        (await context.McpSettings.AnyAsync()).ShouldBeFalse();
    }

    [Test]
    public async Task Without_a_session_every_route_is_401_also_with_a_bearer_header()
    {
        using var anonymous = _factory.CreateGuardedClient();
        using var bearer = _factory.CreateGuardedClient();
        bearer.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await CreateAsync());
        var id = Guid.NewGuid();

        foreach (var client in new[] { anonymous, bearer })
        {
            (await client.GetAsync(TokensPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
            (await client.PostAsJsonAsync(TokensPath, new { label = Label })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
            (await client.DeleteAsync($"{TokensPath}/{id}")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
            (await client.GetAsync(SettingsPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
            (await client.GetAsync(SwitchPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
            (await client.PutAsJsonAsync(SwitchPath, new { enabled = true })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }
    }

    [Test]
    public async Task A_write_without_the_guard_header_is_403_and_changes_nothing()
    {
        using var unguarded = await _factory.CreateSignedInClientAsync(guarded: false);

        (await unguarded.PostAsJsonAsync(TokensPath, new { label = Label })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await unguarded.DeleteAsync($"{TokensPath}/{Guid.NewGuid()}")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await unguarded.PutAsJsonAsync(SwitchPath, new { enabled = true })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        await using var context = TestDatabase.CreateContext();
        (await context.Set<McpAccessToken>().AnyAsync()).ShouldBeFalse();
        (await context.McpSettings.AnyAsync()).ShouldBeFalse();
    }

    private async Task<string> CreateAsync()
    {
        var response = await _client.PostAsJsonAsync(TokensPath, new { label = Label });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty(TokenProperty).GetString()!;
    }

    private async Task<JsonElement> ReadSwitchAsync() => JsonDocument.Parse(await _client.GetStringAsync(SwitchPath)).RootElement;

    private static async Task ShouldBeRefusedAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        response.StatusCode.ShouldBe(status);
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty(CodeProperty).GetString().ShouldBe(code);
    }

    private static async Task ShouldBeInvalidAsync(HttpResponseMessage response, string key)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var errors = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty(ErrorsProperty);
        errors.EnumerateObject().Select(error => error.Name).ShouldBe([key]);
    }

    private static async Task SeedCallsAsync(AuditusDbContext context, Guid tokenId, int count, DateTime occurredUtc)
    {
        for (var index = 0; index < count; index++)
        {
            context.McpCallLog.Add(new McpCallLogEntry
            {
                Id = Guid.NewGuid(),
                OccurredUtc = occurredUtc,
                TokenId = tokenId,
                Method = McpCallMethod.ToolsCall,
                Outcome = McpCallOutcome.Ok,
                ProtocolEra = McpProtocolEra.Modern,
            });
        }

        await context.SaveChangesAsync();
    }
}
