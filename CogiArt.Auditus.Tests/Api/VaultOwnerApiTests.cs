// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using CogiArt.Auditus.Api.Application.Vault;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Presentation.Security;
using CogiArt.Auditus.Tests.Integration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The owner's routes of the channel vault on the real server: the overview (also when no vault exists, and a read creates none), the
/// pairing code (shown once, stored only as a hash, usable by the extension), the device list with its last use, the revocation (the
/// device token is refused at its next request), the owner's label of a device (trimmed, checked, also for a revoked one, never by the
/// device token), the platform and label sent at pairing, the service names of the stored logins, the removal of a revoked device from
/// the list (an active one is refused, the logins and the other devices stay) and the deletion of the vault (a new vault id and no
/// entries, the devices stay paired).
/// Every route needs the owner's session and a write needs the guard header; the pairing code and the deletion also need a fresh
/// sign-in and an unrestricted session, the revocation and the removal an unrestricted session. The device token opens none of these routes.
/// </summary>
[TestFixture]
public class VaultOwnerApiTests
{
    private const string OverviewPath = "/api/vault";
    private const string PairingCodePath = "/api/vault/pairing-code";
    private const string DevicesPath = "/api/vault/devices";
    private const string RecordSegment = "record";
    private const string Instagram = "instagram";
    private const string Discord = "discord";
    private const string CodePattern = "^[0-9A-HJKMNP-TV-Z]{4}-[0-9A-HJKMNP-TV-Z]{4}$";
    private const string DevicesProperty = "devices";
    private const string ServiceNamesProperty = "serviceNames";
    private const string LabelProperty = "label";
    private const string NewLabel = "Dev-PC";
    private const int PairingCodeToleranceSeconds = 60;
    private const int CiphertextBytes = 64;
    private const int FirstVersion = 1;
    private const byte IvSeed = 7;
    private const byte CiphertextSeed = 9;
    private const int OverviewPropertyCount = 4;
    private const int DeviceSummaryPropertyCount = 10;

    private AuditusApiFactory _factory = null!;
    private HttpClient _owner = null!;
    private HttpClient _extension = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = AuditusApiFactory.StartOnKestrel();
        _owner = await _factory.CreateSignedInClientAsync();
        _extension = VaultApiTestSupport.CreateExtensionClient(_factory);
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _extension.Dispose();
        _owner.Dispose();
        _factory.Dispose();
    }

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task The_overview_without_a_vault_is_empty_and_a_read_creates_no_vault()
    {
        var response = await _owner.GetAsync(OverviewPath);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var overview = await VaultApiTestSupport.ReadJsonAsync(response);
        overview.EnumerateObject().Count().ShouldBe(OverviewPropertyCount);
        overview.GetProperty("initialized").GetBoolean().ShouldBeFalse();
        overview.GetProperty("entryCount").GetInt32().ShouldBe(0);
        overview.GetProperty(DevicesProperty).GetArrayLength().ShouldBe(0);
        overview.GetProperty(ServiceNamesProperty).GetArrayLength().ShouldBe(0);
        await using var context = TestDatabase.CreateContext();
        (await context.ChannelVaults.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_pairing_code_is_201_shown_once_stored_only_as_a_hash_and_pairs_the_extension()
    {
        var response = await _owner.PostAsync(PairingCodePath, content: null);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var body = await VaultApiTestSupport.ReadJsonAsync(response);
        body.EnumerateObject().Select(property => property.Name).ShouldBe(["code", "expiresUtc"], ignoreOrder: true);
        var code = body.GetProperty("code").GetString()!;
        Regex.IsMatch(code, CodePattern).ShouldBeTrue(code);
        body.GetProperty("expiresUtc").GetDateTime().ShouldBe(
            DateTime.UtcNow.AddMinutes(VaultDefaults.PairingCodeLifetimeMinutes), TimeSpan.FromSeconds(PairingCodeToleranceSeconds));
        await using (var context = TestDatabase.CreateContext())
        {
            var stored = await context.ChannelVaults.AsNoTracking().SingleAsync();
            stored.PairingCodeHash.ShouldBe(VaultSecretGenerator.HashPairingCode(VaultSecretGenerator.NormalizePairingCode(code)!));
            stored.PairingCodeHash.ShouldNotBe(VaultSecretGenerator.Hash(VaultSecretGenerator.NormalizePairingCode(code)!));
            stored.PairingCodeHash.ShouldNotContain(code.Replace("-", string.Empty));
        }

        var paired = await VaultApiTestSupport.SendPairAsync(_extension, code);

        paired.StatusCode.ShouldBe(HttpStatusCode.Created, await paired.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task A_new_pairing_code_replaces_the_waiting_one()
    {
        var first = await CreateCodeAsync();
        var second = await CreateCodeAsync();

        (await VaultApiTestSupport.SendPairAsync(_extension, first)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await VaultApiTestSupport.SendPairAsync(_extension, second)).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Test]
    public async Task The_overview_lists_the_device_with_its_last_use_and_counts_only_stored_entries()
    {
        var plainKey = await PairAsync();
        var before = await ReadOverviewAsync();
        before.GetProperty(DevicesProperty).GetArrayLength().ShouldBe(1);
        var device = before.GetProperty(DevicesProperty)[0];
        device.EnumerateObject().Count().ShouldBe(DeviceSummaryPropertyCount);
        device.GetProperty("name").GetString().ShouldBe(VaultApiTestSupport.DeviceName);
        device.GetProperty("id").GetGuid().ShouldNotBe(Guid.Empty);
        device.GetProperty("createdUtc").GetDateTime().ShouldBe(DateTime.UtcNow, TimeSpan.FromMinutes(1));
        device.GetProperty("lastUsedUtc").ValueKind.ShouldBe(JsonValueKind.Null);
        device.GetProperty("revokedUtc").ValueKind.ShouldBe(JsonValueKind.Null);
        device.GetProperty(LabelProperty).ValueKind.ShouldBe(JsonValueKind.Null);
        device.GetProperty("os").ValueKind.ShouldBe(JsonValueKind.Null);
        device.GetProperty("arch").ValueKind.ShouldBe(JsonValueKind.Null);
        device.GetProperty("extensionVersion").ValueKind.ShouldBe(JsonValueKind.Null);
        device.GetProperty("extensionTooOld").GetBoolean().ShouldBeFalse();
        before.GetProperty("initialized").GetBoolean().ShouldBeFalse();

        await SetKeyAsync(plainKey);
        var stored = await ReserveAsync(plainKey, Instagram);
        await StoreAsync(plainKey, stored);
        await ReserveAsync(plainKey, Discord);
        var after = await ReadOverviewAsync();

        after.GetProperty(DevicesProperty)[0].GetProperty("lastUsedUtc").GetDateTime().ShouldBe(DateTime.UtcNow, TimeSpan.FromMinutes(1));
        after.GetProperty(DevicesProperty)[0].GetProperty("extensionVersion").GetString().ShouldBe(VaultApiTestSupport.ExtensionVersion);
        after.GetProperty("initialized").GetBoolean().ShouldBeTrue();
        after.GetProperty("entryCount").GetInt32().ShouldBe(1);
        after.GetProperty(ServiceNamesProperty).EnumerateArray().Select(name => name.GetString()).ShouldBe(["Instagram"]);
    }

    [Test]
    public async Task The_overview_names_the_services_of_the_stored_logins_sorted()
    {
        var plainKey = await PairAsync();
        await SetKeyAsync(plainKey);
        await StoreAsync(plainKey, await ReserveAsync(plainKey, Instagram));
        await StoreAsync(plainKey, await ReserveAsync(plainKey, "hackernews"));
        await StoreAsync(plainKey, await ReserveAsync(plainKey, Discord));

        var overview = await ReadOverviewAsync();

        overview.GetProperty("entryCount").GetInt32().ShouldBe(3);
        overview.GetProperty(ServiceNamesProperty).EnumerateArray().Select(name => name.GetString())
            .ShouldBe(["Discord", "Hacker News", "Instagram"]);
    }

    [Test]
    public async Task A_pairing_with_a_label_and_a_platform_shows_them_in_the_overview()
    {
        var response = await _extension.SendAsync(VaultApiTestSupport.Request(
            HttpMethod.Post,
            VaultApiTestSupport.PairPath,
            body: new { code = await CreateCodeAsync(), deviceName = "Edge", label = " PC 2 ", os = "win", arch = "x86-64" }));
        response.StatusCode.ShouldBe(HttpStatusCode.Created);

        var device = (await ReadOverviewAsync()).GetProperty(DevicesProperty)[0];

        device.GetProperty("name").GetString().ShouldBe("Edge");
        device.GetProperty(LabelProperty).GetString().ShouldBe("PC 2");
        device.GetProperty("os").GetString().ShouldBe("win");
        device.GetProperty("arch").GetString().ShouldBe("x86-64");
    }

    [Test]
    public async Task A_rename_is_204_trims_the_label_works_for_a_revoked_device_and_404s_for_an_unknown_one()
    {
        await PairAsync();
        var id = (await ReadOverviewAsync()).GetProperty(DevicesProperty)[0].GetProperty("id").GetGuid();

        var renamed = await _owner.PutAsJsonAsync($"{DevicesPath}/{id}", new { label = $"  {NewLabel}  " });
        (await _owner.DeleteAsync($"{DevicesPath}/{id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var renamedRevoked = await _owner.PutAsJsonAsync($"{DevicesPath}/{id}", new { label = "Old PC" });
        var unknown = await _owner.PutAsJsonAsync($"{DevicesPath}/{Guid.NewGuid()}", new { label = NewLabel });

        renamed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        renamedRevoked.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var device = (await ReadOverviewAsync()).GetProperty(DevicesProperty)[0];
        device.GetProperty(LabelProperty).GetString().ShouldBe("Old PC");
        device.GetProperty("name").GetString().ShouldBe(VaultApiTestSupport.DeviceName);
    }

    [Test]
    public async Task A_rename_to_a_blank_too_long_or_hidden_label_is_400_and_changes_nothing()
    {
        await PairAsync();
        var id = (await ReadOverviewAsync()).GetProperty(DevicesProperty)[0].GetProperty("id").GetGuid();
        (await _owner.PutAsJsonAsync($"{DevicesPath}/{id}", new { label = NewLabel })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        foreach (var label in new[] { "   ", new string('x', VaultDefaults.DeviceLabelLength + 1), "PC\n2", "PC\u202E2", "PC\u200B2" })
        {
            var response = await _owner.PutAsJsonAsync($"{DevicesPath}/{id}", new { label });
            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, label);
        }

        (await ReadOverviewAsync()).GetProperty(DevicesProperty)[0].GetProperty(LabelProperty).GetString().ShouldBe(NewLabel);
    }

    [Test]
    public async Task The_overview_carries_no_secret_of_a_device_or_of_the_vault()
    {
        var plainKey = await PairAsync();
        await SetKeyAsync(plainKey);

        var text = await (await _owner.GetAsync(OverviewPath)).Content.ReadAsStringAsync();

        text.ShouldNotContain(plainKey);
        text.ShouldNotContain(VaultSecretGenerator.Hash(plainKey));
        text.ShouldNotContain(VaultApiTestSupport.ExtensionOrigin);
        text.ToLowerInvariant().ShouldNotContain("wrappedkey");
        text.ToLowerInvariant().ShouldNotContain("salt");
    }

    [Test]
    public async Task A_revoked_device_is_204_refused_at_its_next_request_and_stays_in_the_list()
    {
        var plainKey = await PairAsync();
        var id = (await ReadOverviewAsync()).GetProperty(DevicesProperty)[0].GetProperty("id").GetGuid();

        var revoked = await _owner.DeleteAsync($"{DevicesPath}/{id}");
        var again = await _owner.DeleteAsync($"{DevicesPath}/{id}");
        var unknown = await _owner.DeleteAsync($"{DevicesPath}/{Guid.NewGuid()}");

        revoked.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        again.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var vault = await _extension.SendAsync(VaultApiTestSupport.Request(HttpMethod.Get, VaultApiTestSupport.VaultPath, plainKey));
        vault.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await ReadOverviewAsync()).GetProperty(DevicesProperty)[0].GetProperty("revokedUtc").GetDateTime()
            .ShouldBe(DateTime.UtcNow, TimeSpan.FromMinutes(1));
    }

    [Test]
    public async Task Removing_is_409_for_an_active_device_204_for_a_revoked_one_and_keeps_the_logins_and_the_other_device()
    {
        var removedKey = await PairAsync();
        var removedId = (await ReadOverviewAsync()).GetProperty(DevicesProperty)[0].GetProperty("id").GetGuid();
        var keptKey = await PairAsync();
        await SetKeyAsync(keptKey);
        await StoreAsync(keptKey, await ReserveAsync(keptKey, Instagram));

        var active = await _owner.DeleteAsync($"{DevicesPath}/{removedId}/{RecordSegment}");
        var stillWorks = await _extension.SendAsync(VaultApiTestSupport.Request(HttpMethod.Get, VaultApiTestSupport.VaultPath, removedKey));
        (await _owner.DeleteAsync($"{DevicesPath}/{removedId}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var removed = await _owner.DeleteAsync($"{DevicesPath}/{removedId}/{RecordSegment}");
        var again = await _owner.DeleteAsync($"{DevicesPath}/{removedId}/{RecordSegment}");
        var unknown = await _owner.DeleteAsync($"{DevicesPath}/{Guid.NewGuid()}/{RecordSegment}");

        active.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        stillWorks.StatusCode.ShouldBe(HttpStatusCode.OK);
        removed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        again.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var gone = await _extension.SendAsync(VaultApiTestSupport.Request(HttpMethod.Get, VaultApiTestSupport.VaultPath, removedKey));
        gone.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        var overview = await ReadOverviewAsync();
        var devices = overview.GetProperty(DevicesProperty);
        devices.GetArrayLength().ShouldBe(1);
        devices[0].GetProperty("id").GetGuid().ShouldNotBe(removedId);
        devices[0].GetProperty("revokedUtc").ValueKind.ShouldBe(JsonValueKind.Null);
        overview.GetProperty("entryCount").GetInt32().ShouldBe(1);
        (await ReadDeviceVaultAsync(keptKey)).GetProperty("entries").GetArrayLength().ShouldBe(1);
    }

    [Test]
    public async Task Deleting_the_vault_is_204_gives_a_new_vault_id_and_no_entries_and_the_device_stays_paired()
    {
        var plainKey = await PairAsync();
        await SetKeyAsync(plainKey);
        await StoreAsync(plainKey, await ReserveAsync(plainKey, Instagram));
        var before = await ReadDeviceVaultAsync(plainKey);
        before.GetProperty("entries").GetArrayLength().ShouldBe(1);

        var response = await _owner.DeleteAsync(OverviewPath);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await response.Content.ReadAsStringAsync()).ShouldBeEmpty();
        var after = await ReadDeviceVaultAsync(plainKey);
        after.GetProperty("vaultId").GetGuid().ShouldNotBe(before.GetProperty("vaultId").GetGuid());
        after.GetProperty("initialized").GetBoolean().ShouldBeFalse();
        after.GetProperty("keyVersion").GetInt32().ShouldBe(0);
        after.GetProperty("entries").GetArrayLength().ShouldBe(0);
        var overview = await ReadOverviewAsync();
        overview.GetProperty("initialized").GetBoolean().ShouldBeFalse();
        overview.GetProperty("entryCount").GetInt32().ShouldBe(0);
        overview.GetProperty(DevicesProperty).GetArrayLength().ShouldBe(1);
    }

    [Test]
    public async Task Deleting_a_vault_that_does_not_exist_is_204()
    {
        var response = await _owner.DeleteAsync(OverviewPath);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task Without_a_session_every_route_is_401_and_the_device_token_opens_none()
    {
        var plainKey = await PairAsync();
        using var anonymous = _factory.CreateGuardedClient();
        var id = (await ReadOverviewAsync()).GetProperty(DevicesProperty)[0].GetProperty("id").GetGuid();

        var requests = new Func<HttpClient, Task<HttpResponseMessage>>[]
        {
            client => client.GetAsync(OverviewPath),
            client => client.PostAsync(PairingCodePath, content: null),
            client => client.DeleteAsync($"{DevicesPath}/{id}"),
            client => client.DeleteAsync($"{DevicesPath}/{id}/{RecordSegment}"),
            client => client.PutAsJsonAsync($"{DevicesPath}/{id}", new { label = NewLabel }),
            client => client.DeleteAsync(OverviewPath),
        };
        foreach (var send in requests)
        {
            (await send(anonymous)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        foreach (var (method, path) in new[]
                 {
                     (HttpMethod.Get, OverviewPath), (HttpMethod.Post, PairingCodePath), (HttpMethod.Delete, $"{DevicesPath}/{id}"),
                     (HttpMethod.Delete, OverviewPath), (HttpMethod.Put, $"{DevicesPath}/{id}"),
                     (HttpMethod.Delete, $"{DevicesPath}/{id}/{RecordSegment}"),
                 })
        {
            var body = method == HttpMethod.Put ? new { label = NewLabel } : null;
            var response = await _extension.SendAsync(VaultApiTestSupport.Request(method, path, plainKey, body));
            response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, $"{method} {path}");
        }

        var listed = (await ReadOverviewAsync()).GetProperty(DevicesProperty);
        listed.GetArrayLength().ShouldBe(1);
        var unchanged = listed[0];
        unchanged.GetProperty("revokedUtc").ValueKind.ShouldBe(JsonValueKind.Null);
        unchanged.GetProperty(LabelProperty).ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task A_write_without_the_guard_header_is_403_and_changes_nothing()
    {
        var plainKey = await PairAsync();
        await SetKeyAsync(plainKey);
        var id = (await ReadOverviewAsync()).GetProperty(DevicesProperty)[0].GetProperty("id").GetGuid();
        using var unguarded = await _factory.CreateSignedInClientAsync(guarded: false);

        (await unguarded.PostAsync(PairingCodePath, content: null)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await unguarded.DeleteAsync($"{DevicesPath}/{id}")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await unguarded.DeleteAsync($"{DevicesPath}/{id}/{RecordSegment}")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await unguarded.PutAsJsonAsync($"{DevicesPath}/{id}", new { label = NewLabel })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await unguarded.DeleteAsync(OverviewPath)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        await using var context = TestDatabase.CreateContext();
        var vault = await context.ChannelVaults.AsNoTracking().SingleAsync();
        vault.PairingCodeHash.ShouldBeNull();
        vault.IsInitialized.ShouldBeTrue();
        var device = await context.VaultDevices.AsNoTracking().SingleAsync();
        device.RevokedUtc.ShouldBeNull();
        device.Label.ShouldBeNull();
    }

    [Test]
    public void The_owner_writes_need_their_session_policies()
    {
        var policies = _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.RoutePattern.RawText!.TrimStart('/').StartsWith("api/vault", StringComparison.Ordinal)
                && !endpoint.RoutePattern.RawText!.TrimStart('/').StartsWith("api/vault/device/", StringComparison.Ordinal))
            .ToDictionary(
                endpoint => $"{endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods.Single()} "
                    + endpoint.RoutePattern.RawText!.TrimStart('/'),
                endpoint => endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(data => data.Policy).ToList());

        policies.Keys.ShouldBe(
            [
                "GET api/vault", "GET api/vault/extension/{target}", "POST api/vault/pairing-code", "PUT api/vault/devices/{id:guid}",
                "DELETE api/vault/devices/{id:guid}", "DELETE api/vault/devices/{id:guid}/record", "DELETE api/vault",
            ],
            ignoreOrder: true);
        policies["GET api/vault"].ShouldBeEmpty();
        policies["GET api/vault/extension/{target}"].ShouldBeEmpty();
        policies["POST api/vault/pairing-code"].ShouldBe([UnrestrictedSessionRequirement.PolicyName]);
        policies["PUT api/vault/devices/{id:guid}"].ShouldBe([UnrestrictedSessionRequirement.SessionPolicyName]);
        policies["DELETE api/vault/devices/{id:guid}"].ShouldBe([UnrestrictedSessionRequirement.SessionPolicyName]);
        policies["DELETE api/vault/devices/{id:guid}/record"].ShouldBe([UnrestrictedSessionRequirement.SessionPolicyName]);
        policies["DELETE api/vault"].ShouldBe([UnrestrictedSessionRequirement.PolicyName]);
    }

    private async Task<string> CreateCodeAsync()
    {
        var response = await _owner.PostAsync(PairingCodePath, content: null);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await VaultApiTestSupport.ReadJsonAsync(response)).GetProperty("code").GetString()!;
    }

    private async Task<string> PairAsync()
    {
        var response = await VaultApiTestSupport.SendPairAsync(_extension, await CreateCodeAsync());
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await VaultApiTestSupport.ReadJsonAsync(response)).GetProperty("plainKey").GetString()!;
    }

    private async Task<JsonElement> ReadOverviewAsync()
    {
        var response = await _owner.GetAsync(OverviewPath);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await VaultApiTestSupport.ReadJsonAsync(response);
    }

    private async Task<JsonElement> ReadDeviceVaultAsync(string plainKey)
    {
        var response = await _extension.SendAsync(VaultApiTestSupport.Request(HttpMethod.Get, VaultApiTestSupport.VaultPath, plainKey));
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await VaultApiTestSupport.ReadJsonAsync(response);
    }

    private async Task SetKeyAsync(string plainKey)
    {
        var response = await _extension.SendAsync(
            VaultApiTestSupport.Request(HttpMethod.Put, VaultApiTestSupport.KeyPath, plainKey, VaultApiTestSupport.KeyBody()));
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private async Task<Guid> ReserveAsync(string plainKey, string serviceKey)
    {
        var response = await _extension.SendAsync(
            VaultApiTestSupport.Request(HttpMethod.Post, VaultApiTestSupport.EntriesPath, plainKey, new { serviceKey }));
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await VaultApiTestSupport.ReadJsonAsync(response)).GetProperty("entryId").GetGuid();
    }

    private async Task StoreAsync(string plainKey, Guid entryId)
    {
        var response = await _extension.SendAsync(VaultApiTestSupport.Request(
            HttpMethod.Put,
            $"{VaultApiTestSupport.EntriesPath}/{entryId}",
            plainKey,
            new
            {
                version = FirstVersion,
                iv = VaultApiTestSupport.Bytes(VaultApiTestSupport.IvBytes, IvSeed),
                ciphertext = VaultApiTestSupport.Bytes(CiphertextBytes, CiphertextSeed),
            }));
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }
}
