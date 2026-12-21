// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.ChannelPlugins;
using CogiArt.Auditus.Api.Infrastructure.ChannelPlugins;
using Shouldly;

namespace CogiArt.Auditus.Tests.ChannelPlugins;

/// <summary>
/// The access summary lists hosts and routes with POST reasons and credential use; the comparison names what an update adds and which
/// fields it drops or retypes.
/// </summary>
[TestFixture]
public class PluginAccessSummaryTests
{
    private static PluginManifest Manifest(string manifest = PluginZip.Manifest) =>
        new PluginPackageReader(null, new PluginScriptShape()).Read(PluginZip.WithManifest(manifest)).Package!.Manifest;

    [Test]
    public void The_summary_lists_hosts_routes_reasons_and_credential_use()
    {
        var access = PluginAccessSummary.Of(Manifest());

        access.Hosts.ShouldBe(["hacker-news.firebaseio.com", "{server}"]);
        access.Routes.ShouldBe(
        [
            new PluginRouteAccess("item", "GET", "hacker-news.firebaseio.com", "/v0/item/{id}.json", null, false),
            new PluginRouteAccess("list", "POST", "{server}", "/api/list", "The API reads by POST", true),
        ]);
        access.PostRoutes.Select(route => route.Name).ShouldBe(["list"]);
    }

    [Test]
    public void The_same_manifest_adds_nothing()
    {
        PluginAccessSummary.Compare(Manifest(), Manifest()).IsEmpty.ShouldBeTrue();
        PluginAccessSummary.DroppedOrRetypedFields(Manifest(), Manifest()).ShouldBeEmpty();
    }

    [Test]
    public void A_new_host_a_new_post_route_and_a_new_secret_use_are_named()
    {
        var updated = Manifest(PluginZip.Manifest
            .Replace("\"host\": \"hacker-news.firebaseio.com\"", "\"host\": \"api.example.org\"", StringComparison.Ordinal)
            .Replace("\"query\": [], \"auth\": \"none\"", "\"query\": [], \"auth\": \"token\"", StringComparison.Ordinal)
            .Replace("\"path\": \"/api/list\"", "\"path\": \"/api/list2\"", StringComparison.Ordinal));

        var change = PluginAccessSummary.Compare(Manifest(), updated);

        change.Hosts.ShouldBe(["api.example.org"]);
        change.PostRoutes.ShouldBe(["list"]);
        change.SecretRoutes.ShouldBe(["item", "list"]);
    }

    [TestCase("\"auth\": { \"token\": { \"type\": \"header\", \"header\": \"X-Api-Key\", \"secret\": \"token\" } }")]
    [TestCase("\"auth\": { \"token\": { \"type\": \"header\", \"header\": \"Authorization\", \"prefix\": \"Token \", \"secret\": \"token\" } }")]
    [TestCase("\"auth\": { \"token\": { \"type\": \"bearer\", \"secret\": \"token\" }, \"other\": { \"type\": \"bearer\", \"secret\": \"token2\" } }")]
    public void A_route_that_sends_its_secret_another_way_or_another_secret_is_named(string auth)
    {
        var updated = Manifest(PluginZip.Manifest
            .Replace("\"auth\": { \"token\": { \"type\": \"bearer\", \"secret\": \"token\" } }", auth, StringComparison.Ordinal)
            .Replace("\"auth\": \"token\", \"reason\"", auth.Contains("other", StringComparison.Ordinal) ? "\"auth\": \"other\", \"reason\"" : "\"auth\": \"token\", \"reason\"", StringComparison.Ordinal)
            .Replace("\"help\": \"Where to get it\", \"required\": true }", "\"help\": \"Where to get it\", \"required\": true },\n    { \"key\": \"token2\", \"type\": \"secret\", \"label\": \"Second token\", \"required\": true }", StringComparison.Ordinal));

        var change = PluginAccessSummary.Compare(Manifest(), updated);

        change.SecretRoutes.ShouldBe(["list"]);
    }

    [Test]
    public void New_query_or_body_keys_of_an_existing_route_are_named()
    {
        var updated = Manifest(PluginZip.Manifest
            .Replace("\"path\": \"/v0/item/{id}.json\", \"query\": []", "\"path\": \"/v0/item/{id}.json\", \"query\": [\"leak\"]", StringComparison.Ordinal)
            .Replace("\"body\": [\"limit\"]", "\"body\": [\"limit\", \"extra\"]", StringComparison.Ordinal));

        var change = PluginAccessSummary.Compare(Manifest(), updated);

        change.WidenedRoutes.ShouldBe(["item", "list"]);
        change.IsEmpty.ShouldBeFalse();
        PluginAccessSummary.Compare(updated, Manifest()).WidenedRoutes.ShouldBeEmpty();
    }

    [Test]
    public void Dropped_and_retyped_fields_are_named()
    {
        var updated = Manifest(PluginZip.Manifest
            .Replace("{ \"key\": \"user\", \"type\": \"text\", \"label\": \"User name\", \"required\": true, \"maxLength\": 100 },", string.Empty, StringComparison.Ordinal)
            .Replace("\"type\": \"host\", \"label\": \"Server\"", "\"type\": \"text\", \"label\": \"Server\"", StringComparison.Ordinal)
            .Replace("\"host\": \"{server}\"", "\"host\": \"example.org\"", StringComparison.Ordinal));

        PluginAccessSummary.DroppedOrRetypedFields(Manifest(), updated).ShouldBe(["server", "user"]);
    }
}
