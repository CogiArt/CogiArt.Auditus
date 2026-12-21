// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using CogiArt.Auditus.Tests.Integration;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The extension version check of the device routes on the real server: a device request without the version header, with a malformed
/// one or with a version below the server's minimum is refused with 426 and the word <c>ExtensionTooOld</c>; the minimum and anything
/// newer pass. A request without a valid token stays 401 (the extension drops its pairing on a 401, never on a 426), the anonymous
/// pairing needs no version, and the owner's own routes never ask for it. A well-formed version, also a too old one, shows in the
/// owner's device list as the last seen version; a malformed one is never stored.
/// </summary>
[TestFixture]
public class VaultExtensionVersionApiTests
{
    private const string VaultOverviewPath = "/api/vault";
    private const string DevicesProperty = "devices";
    private const string ExtensionVersionProperty = "extensionVersion";
    private const string ExtensionTooOldProperty = "extensionTooOld";
    private const string TooOld = "ExtensionTooOld";
    private const string OlderVersion = "0.2.0";
    private const string NewerVersion = "1.0.0";

    private AuditusApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = AuditusApiFactory.StartOnKestrel();
        _client = VaultApiTestSupport.CreateExtensionClient(_factory);
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [TestCase(null)]
    [TestCase("")]
    [TestCase("0.2")]
    [TestCase("0.2.0.1")]
    [TestCase("v0.2.0")]
    [TestCase("00.2.0")]
    [TestCase("0.2.0-beta")]
    [TestCase("65536.0.0")]
    [TestCase(OlderVersion)]
    public async Task A_device_request_without_a_new_enough_version_is_426_ExtensionTooOld(string? version)
    {
        var plainKey = await VaultApiTestSupport.PairAsync(_client);

        var read = await _client.SendAsync(
            VaultApiTestSupport.Request(HttpMethod.Get, VaultApiTestSupport.VaultPath, plainKey, extensionVersion: version));
        var write = await _client.SendAsync(VaultApiTestSupport.Request(
            HttpMethod.Put, VaultApiTestSupport.KeyPath, plainKey, VaultApiTestSupport.KeyBody(), extensionVersion: version));

        await VaultApiTestSupport.ShouldBeRefusedAsync(read, HttpStatusCode.UpgradeRequired, TooOld);
        await VaultApiTestSupport.ShouldBeRefusedAsync(write, HttpStatusCode.UpgradeRequired, TooOld);
    }

    [TestCase(VaultApiTestSupport.ExtensionVersion)]
    [TestCase(NewerVersion)]
    public async Task The_minimum_version_and_a_newer_one_pass(string version)
    {
        var plainKey = await VaultApiTestSupport.PairAsync(_client);

        var read = await _client.SendAsync(
            VaultApiTestSupport.Request(HttpMethod.Get, VaultApiTestSupport.VaultPath, plainKey, extensionVersion: version));

        read.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task Two_version_headers_count_as_none()
    {
        var plainKey = await VaultApiTestSupport.PairAsync(_client);
        using var request = VaultApiTestSupport.Request(HttpMethod.Get, VaultApiTestSupport.VaultPath, plainKey);
        request.Headers.TryAddWithoutValidation(VaultApiTestSupport.ExtensionVersionHeader, NewerVersion).ShouldBeTrue();

        await VaultApiTestSupport.ShouldBeRefusedAsync(await _client.SendAsync(request), HttpStatusCode.UpgradeRequired, TooOld);
    }

    [Test]
    public async Task Without_a_valid_token_it_stays_401_also_without_a_version()
    {
        var response = await _client.SendAsync(
            VaultApiTestSupport.Request(HttpMethod.Get, VaultApiTestSupport.VaultPath, extensionVersion: null));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await response.Content.ReadAsStringAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task The_pairing_needs_no_version_and_stores_none()
    {
        await VaultApiTestSupport.SeedPairingCodeAsync();

        var response = await _client.SendAsync(VaultApiTestSupport.Request(
            HttpMethod.Post,
            VaultApiTestSupport.PairPath,
            body: new { code = VaultApiTestSupport.PairingCode, deviceName = VaultApiTestSupport.DeviceName },
            extensionVersion: null));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var device = (await ReadOverviewAsync()).GetProperty(DevicesProperty)[0];
        device.GetProperty(ExtensionVersionProperty).ValueKind.ShouldBe(JsonValueKind.Null);
        device.GetProperty(ExtensionTooOldProperty).GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task The_owner_list_shows_the_last_well_formed_version_also_a_too_old_one_and_never_a_malformed_one()
    {
        var plainKey = await VaultApiTestSupport.PairAsync(_client);

        await _client.SendAsync(
            VaultApiTestSupport.Request(HttpMethod.Get, VaultApiTestSupport.VaultPath, plainKey, extensionVersion: OlderVersion));
        var tooOld = (await ReadOverviewAsync()).GetProperty(DevicesProperty)[0];
        tooOld.GetProperty(ExtensionVersionProperty).GetString().ShouldBe(OlderVersion);
        tooOld.GetProperty(ExtensionTooOldProperty).GetBoolean().ShouldBeTrue();

        await _client.SendAsync(
            VaultApiTestSupport.Request(HttpMethod.Get, VaultApiTestSupport.VaultPath, plainKey, extensionVersion: "x'; DROP TABLE"));
        (await ReadOverviewAsync()).GetProperty(DevicesProperty)[0].GetProperty(ExtensionVersionProperty).GetString().ShouldBe(OlderVersion);

        await _client.SendAsync(VaultApiTestSupport.Request(HttpMethod.Get, VaultApiTestSupport.VaultPath, plainKey));
        var current = (await ReadOverviewAsync()).GetProperty(DevicesProperty)[0];
        current.GetProperty(ExtensionVersionProperty).GetString().ShouldBe(VaultApiTestSupport.ExtensionVersion);
        current.GetProperty(ExtensionTooOldProperty).GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task A_used_browser_that_never_sent_a_version_shows_as_too_old_without_a_version()
    {
        var plainKey = await VaultApiTestSupport.PairAsync(_client);

        var response = await _client.SendAsync(
            VaultApiTestSupport.Request(HttpMethod.Get, VaultApiTestSupport.VaultPath, plainKey, extensionVersion: null));

        response.StatusCode.ShouldBe(HttpStatusCode.UpgradeRequired);
        var device = (await ReadOverviewAsync()).GetProperty(DevicesProperty)[0];
        device.GetProperty(ExtensionVersionProperty).ValueKind.ShouldBe(JsonValueKind.Null);
        device.GetProperty(ExtensionTooOldProperty).GetBoolean().ShouldBeTrue();
    }

    private async Task<JsonElement> ReadOverviewAsync()
    {
        using var owner = await _factory.CreateSignedInClientAsync();
        var response = await owner.GetAsync(VaultOverviewPath);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await VaultApiTestSupport.ReadJsonAsync(response);
    }
}
