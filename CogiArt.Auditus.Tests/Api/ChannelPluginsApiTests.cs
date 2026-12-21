// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Tests.Application;
using CogiArt.Auditus.Tests.ChannelPlugins;
using CogiArt.Auditus.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The channel plugin routes end to end with a fake runner: the preview reads a raw ZIP and stores nothing, a body over the package
/// limit is 413, the install takes only the previewed bytes and alerts the owner, an account is created through the plugin's check
/// and keeps the plugin from being removed (409 with the count), only a successful install, switch or removal writes the alert row, and the list shows the plugin with its fields and accounts.
/// </summary>
[TestFixture]
public class ChannelPluginsApiTests
{
    private const string PluginsPath = "/api/channel-plugins";
    private const string PreviewPath = "/api/channel-plugins/preview";
    private const string AccountsPath = "/api/plugin-accounts";
    private const string ZipMediaType = "application/zip";
    private const string PluginId = "hacker-news";

    private FakeChannelPluginRunner _runner = null!;
    private AuditusApiFactory _factory = null!;
    private HttpClient _client = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _runner = new FakeChannelPluginRunner();
        _factory = new AuditusApiFactory(services => services.AddSingleton<IChannelPluginRunner>(_runner));
        _client = await _factory.CreateSignedInClientAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        _client.Dispose();
        _factory.Dispose();
        await TestDatabase.RemoveOwnerAsync();
        await TestDatabase.ResetAsync();
    }

    [Test]
    public async Task The_preview_describes_the_package_and_stores_nothing()
    {
        var response = await _client.PostAsync(PreviewPath + "?language=en", Zip(PluginZip.Valid()));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        body.GetProperty("id").GetString().ShouldBe(PluginId);
        body.GetProperty("sha256").GetString().ShouldBe(PluginPackageReader.HashOf(PluginZip.Valid()));
        body.GetProperty("installedVersion").ValueKind.ShouldBe(JsonValueKind.Null);
        body.GetProperty("isDowngrade").GetBoolean().ShouldBeFalse();
        body.GetProperty("fields").EnumerateArray()
            .Select(field => (field.GetProperty("key").GetString(), field.GetProperty("type").GetString(), field.GetProperty("maxLength").GetInt32()))
            .ShouldBe([("server", "host", ChannelPluginLimits.MaxFieldValueChars), ("user", "text", 100), ("token", "secret", ChannelPluginLimits.MaxFieldValueChars)]);
        body.GetProperty("installedSha256").ValueKind.ShouldBe(JsonValueKind.Null);
        body.GetProperty("access").GetProperty("routes").GetArrayLength().ShouldBe(2);
        await using var context = TestDatabase.CreateContext();
        (await context.ChannelPlugins.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_refused_package_names_its_reason_and_an_oversized_body_is_413()
    {
        var refused = await _client.PostAsync(PreviewPath, Zip([1, 2, 3]));
        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        JsonDocument.Parse(await refused.Content.ReadAsStringAsync()).RootElement.GetProperty("reason").GetString().ShouldBe("notZip");

        var oversized = await _client.PostAsync(PreviewPath, Zip(new byte[ChannelPluginLimits.MaxPackageBytes + 1]));
        oversized.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
    }

    [Test]
    public async Task Only_the_previewed_bytes_over_the_previewed_installation_install_and_the_owner_is_alerted()
    {
        var package = PluginZip.Valid();
        var mismatch = await _client.PostAsync($"{PluginsPath}?sha256={new string('0', 64)}", Zip(package));
        mismatch.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        JsonDocument.Parse(await mismatch.Content.ReadAsStringAsync()).RootElement.GetProperty("reason").GetString().ShouldBe("hashMismatch");

        var installed = await _client.PostAsync($"{PluginsPath}?sha256={PluginPackageReader.HashOf(package)}", Zip(package));
        installed.StatusCode.ShouldBe(HttpStatusCode.Created);
        var hash = PluginPackageReader.HashOf(package);
        (await _client.PostAsync($"{PluginsPath}?sha256={hash}", Zip(package))).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await _client.PostAsync($"{PluginsPath}?sha256={hash}&installedSha256={new string('0', 64)}", Zip(package)))
            .StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var again = await _client.PostAsync($"{PluginsPath}?sha256={hash}&installedSha256={hash}", Zip(package));
        again.StatusCode.ShouldBe(HttpStatusCode.OK);

        await using var context = TestDatabase.CreateContext();
        (await context.SignInEvents.CountAsync(row => row.Kind == SignInEventKind.ChannelPluginsChanged)).ShouldBe(2);
        var stored = await context.ChannelPlugins.SingleAsync();
        (stored.IsEnabled, stored.OpenLinkHost, stored.HostFieldKey).ShouldBe((true, "news.ycombinator.com", "server"));
    }

    [Test]
    public async Task An_account_is_created_through_the_check_and_keeps_the_plugin_from_being_removed()
    {
        var package = PluginZip.Valid();
        (await _client.PostAsync($"{PluginsPath}?sha256={PluginPackageReader.HashOf(package)}", Zip(package)))
            .StatusCode.ShouldBe(HttpStatusCode.Created);
        _runner.Check = new PluginCheckResult(PluginRunOutcome.Ok, new PluginAccountIdentity("u1", "Owner"));
        var values = new Dictionary<string, string> { ["server"] = "example.org", ["user"] = "me", ["token"] = "secret-token" };

        var shortSecret = await _client.PostAsJsonAsync(
            AccountsPath, new { pluginId = PluginId, values = new Dictionary<string, string>(values) { ["token"] = "short" } });
        shortSecret.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        JsonDocument.Parse(await shortSecret.Content.ReadAsStringAsync()).RootElement.GetProperty("field").GetString().ShouldBe("token");
        _runner.Checks.ShouldBeEmpty();

        var created = await _client.PostAsJsonAsync(AccountsPath, new { pluginId = PluginId, values });
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await created.Content.ReadAsStringAsync()).ShouldNotContain("secret-token");
        (await _client.PostAsJsonAsync(AccountsPath, new { pluginId = PluginId, values })).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        _runner.Check = new PluginCheckResult(PluginRunOutcome.SignInRequired, null);
        var refused = await _client.PostAsJsonAsync(
            AccountsPath, new { pluginId = PluginId, values = new Dictionary<string, string>(values) { ["user"] = "other" } });
        refused.StatusCode.ShouldBe(HttpStatusCode.FailedDependency);

        var removal = await _client.DeleteAsync($"{PluginsPath}/{PluginId}");
        removal.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        JsonDocument.Parse(await removal.Content.ReadAsStringAsync()).RootElement.GetProperty("accounts").GetInt32().ShouldBe(1);

        var list = JsonDocument.Parse(await _client.GetStringAsync(PluginsPath + "?language=en")).RootElement;
        var plugin = list.EnumerateArray().Single();
        plugin.GetProperty("accounts").GetInt32().ShouldBe(1);
        plugin.GetProperty("fields").EnumerateArray().Select(field => field.GetProperty("type").GetString()).ShouldBe(["host", "text", "secret"]);
        plugin.GetProperty("fields").EnumerateArray().Select(field => field.GetProperty("maxLength").GetInt32())
            .ShouldBe([ChannelPluginLimits.MaxFieldValueChars, 100, ChannelPluginLimits.MaxFieldValueChars]);

        (await _client.PutAsJsonAsync($"{PluginsPath}/{PluginId}/enabled", new { enabled = false })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _client.PutAsJsonAsync($"{PluginsPath}/unknown-plugin/enabled", new { enabled = false })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await _client.DeleteAsync($"{PluginsPath}/unknown-plugin")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await AlertsAsync()).ShouldBe(2);

        await using (var context = TestDatabase.CreateContext())
        {
            await context.SourceAccounts.Where(account => account.Kind == SourceKind.Plugin).ExecuteDeleteAsync();
        }

        (await _client.DeleteAsync($"{PluginsPath}/{PluginId}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await AlertsAsync()).ShouldBe(3);
    }

    [Test]
    public async Task An_older_package_is_shown_as_a_downgrade_and_an_update_keeps_a_switched_off_plugin_off()
    {
        var package = PluginZip.Valid();
        (await _client.PostAsync($"{PluginsPath}?sha256={PluginPackageReader.HashOf(package)}", Zip(package)))
            .StatusCode.ShouldBe(HttpStatusCode.Created);
        (await _client.PutAsJsonAsync($"{PluginsPath}/{PluginId}/enabled", new { enabled = false })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var older = PluginZip.WithManifest(PluginZip.Manifest.Replace("\"version\": \"1.0.0\"", "\"version\": \"0.9.0\"", StringComparison.Ordinal));

        var preview = JsonDocument.Parse(await (await _client.PostAsync(PreviewPath, Zip(older))).Content.ReadAsStringAsync()).RootElement;
        (preview.GetProperty("version").GetString(), preview.GetProperty("installedVersion").GetString()).ShouldBe(("0.9.0", "1.0.0"));
        preview.GetProperty("isDowngrade").GetBoolean().ShouldBeTrue();
        preview.GetProperty("installedSha256").GetString().ShouldBe(PluginPackageReader.HashOf(package));

        (await _client.PostAsync(
                $"{PluginsPath}?sha256={PluginPackageReader.HashOf(older)}&installedSha256={PluginPackageReader.HashOf(package)}", Zip(older)))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
        await using var context = TestDatabase.CreateContext();
        var stored = await context.ChannelPlugins.SingleAsync();
        (stored.Version, stored.IsEnabled).ShouldBe(("0.9.0", false));
    }

    private static async Task<int> AlertsAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.SignInEvents.CountAsync(row => row.Kind == SignInEventKind.ChannelPluginsChanged);
    }

    private static ByteArrayContent Zip(byte[] bytes)
    {
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue(ZipMediaType);
        return content;
    }
}
