// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.ChannelPlugins;
using CogiArt.Auditus.Api.Infrastructure.ChannelPlugins;
using Shouldly;

namespace CogiArt.Auditus.Tests.ChannelPlugins;

/// <summary>
/// Each manifest rule of design section 2, changed one at a time in the valid sample manifest, refuses with its reason.
/// </summary>
[TestFixture]
public class PluginManifestValidationTests
{
    private const string ItemRoute = """{ "name": "item", "method": "GET", "host": "hacker-news.firebaseio.com", "path": "/v0/item/{id}.json", "query": [], "auth": "none" }""";
    private const string BearerAuth = """ "auth": { "token": { "type": "bearer", "secret": "token" } }""";

    private static readonly PluginPackageReader Reader = new(null, new PluginScriptShape());

    private static PluginPackageRefusal? Refusal(string from, string to)
    {
        PluginZip.Manifest.ShouldContain(from);
        return Reader.Read(PluginZip.WithManifest(PluginZip.Manifest.Replace(from, to, StringComparison.Ordinal))).Refusal;
    }

    private static PluginPackageReadResult WithRoute(string route) =>
        Reader.Read(PluginZip.WithManifest(PluginZip.Manifest.Replace(ItemRoute, route, StringComparison.Ordinal)));

    [TestCase("\"type\": \"channel\"", "\"type\": \"language\"", PluginPackageRefusal.TypeLanguage)]
    [TestCase("\"type\": \"channel\"", "\"type\": \"theme\"", PluginPackageRefusal.TypeUnknown)]
    [TestCase("\"format\": 1", "\"format\": 2", PluginPackageRefusal.FormatUnsupported)]
    [TestCase("\"minAuditusApi\": 1", "\"minAuditusApi\": 2", PluginPackageRefusal.ApiTooNew)]
    [TestCase("\"id\": \"hacker-news\"", "\"id\": \"Hacker\"", PluginPackageRefusal.InvalidId)]
    [TestCase("\"id\": \"hacker-news\"", "\"id\": \"hn\"", PluginPackageRefusal.InvalidId)]
    [TestCase("\"version\": \"1.0.0\"", "\"version\": \"1.0\"", PluginPackageRefusal.InvalidVersion)]
    [TestCase("\"name\": \"Hacker News (example)\"", "\"name\": \"<script>x</script>\"", PluginPackageRefusal.InvalidText)]
    [TestCase("\"name\": \"Hacker News (example)\"", "\"name\": \"Hacker News\"", PluginPackageRefusal.InvalidText)]
    [TestCase("\"name\": \"Hacker News (example)\"", "\"name\": \"hacker-news\"", PluginPackageRefusal.InvalidText)]
    [TestCase("\"name\": \"Hacker News (example)\"", "\"name\": \"Tele gram\"", PluginPackageRefusal.InvalidText)]
    [TestCase("\"name\": \"Hacker News (example)\"", "\"name\": \"Ha\\u202Eck\"", PluginPackageRefusal.InvalidText)]
    [TestCase("\"name\": \"Hacker News (example)\"", "\"name\": \"Ha\\u200Bck\"", PluginPackageRefusal.InvalidText)]
    [TestCase("\"label\": \"Server\"", "\"label\": \"Ser\\u2066ver\"", PluginPackageRefusal.InvalidText)]
    [TestCase("\"name\": \"Hacker News (example)\"", "\"name\": \"\"", PluginPackageRefusal.InvalidText)]
    [TestCase("\"homepage\": \"https://example.org\"", "\"homepage\": \"http://example.org\"", PluginPackageRefusal.InvalidText)]
    [TestCase("\"licence\": \"AGPL-3.0-only\"", "\"licence\": \"AGPL\", \"extra\": 1", PluginPackageRefusal.ManifestInvalid)]
    [TestCase("\"format\": 1,", "\"format\": 1, // comment\n", PluginPackageRefusal.ManifestInvalid)]
    [TestCase("\"type\": \"host\", \"label\": \"Server\"", "\"type\": \"file\", \"label\": \"Server\"", PluginPackageRefusal.InvalidField)]
    [TestCase("{ \"key\": \"user\", \"type\": \"text\"", "{ \"key\": \"user\", \"type\": \"host\"", PluginPackageRefusal.InvalidField)]
    [TestCase("\"key\": \"user\"", "\"key\": \"server\"", PluginPackageRefusal.InvalidField)]
    [TestCase("\"maxLength\": 100", "\"maxLength\": 0", PluginPackageRefusal.InvalidField)]
    [TestCase("\"secret\": \"token\" }", "\"secret\": \"user\" }", PluginPackageRefusal.InvalidAuth)]
    [TestCase("\"type\": \"bearer\", \"secret\": \"token\"", "\"type\": \"header\", \"header\": \"Cookie\", \"secret\": \"token\"", PluginPackageRefusal.InvalidAuth)]
    [TestCase("\"type\": \"bearer\", \"secret\": \"token\"", "\"type\": \"header\", \"header\": \"Content-Type\", \"secret\": \"token\"", PluginPackageRefusal.InvalidAuth)]
    [TestCase("\"type\": \"bearer\", \"secret\": \"token\"", "\"type\": \"query\", \"secret\": \"token\"", PluginPackageRefusal.InvalidAuth)]
    [TestCase("\"type\": \"bearer\", \"secret\": \"token\"", "\"type\": \"header\", \"header\": \"X-HTTP-Method-Override\", \"secret\": \"token\"", PluginPackageRefusal.InvalidAuth)]
    [TestCase("\"type\": \"bearer\", \"secret\": \"token\"", "\"type\": \"header\", \"header\": \"x-method-override\", \"secret\": \"token\"", PluginPackageRefusal.InvalidAuth)]
    [TestCase("\"type\": \"bearer\", \"secret\": \"token\"", "\"type\": \"header\", \"header\": \"X-HTTP-Method\", \"secret\": \"token\"", PluginPackageRefusal.InvalidAuth)]
    [TestCase("\"type\": \"bearer\", \"secret\": \"token\"", "\"type\": \"header\", \"header\": \"X-Original-URL\", \"secret\": \"token\"", PluginPackageRefusal.InvalidAuth)]
    [TestCase("\"type\": \"bearer\", \"secret\": \"token\"", "\"type\": \"header\", \"header\": \"x-rewrite-url\", \"secret\": \"token\"", PluginPackageRefusal.InvalidAuth)]
    [TestCase("\"auth\": \"token\"", "\"auth\": \"other\"", PluginPackageRefusal.InvalidAuth)]
    [TestCase("\"type\": \"bearer\", \"secret\": \"token\"", "\"type\": \"body\", \"key\": \"limit\", \"secret\": \"token\"", PluginPackageRefusal.InvalidAuth)]
    [TestCase("\"reason\": \"The API reads by POST\"", "\"note\": \"x\"", PluginPackageRefusal.InvalidRoute)]
    [TestCase(", \"reason\": \"The API reads by POST\"", "", PluginPackageRefusal.InvalidText)]
    [TestCase("\"method\": \"POST\"", "\"method\": \"DELETE\"", PluginPackageRefusal.InvalidRoute)]
    [TestCase("\"openLink\": \"https://news.ycombinator.com/item?id={id}\"", "\"openLink\": \"http://news.ycombinator.com/item?id={id}\"", PluginPackageRefusal.InvalidOpenLink)]
    [TestCase("\"openLink\": \"https://news.ycombinator.com/item?id={id}\"", "\"openLink\": \"https://news.ycombinator.com/item?id={user}\"", PluginPackageRefusal.InvalidOpenLink)]
    [TestCase("\"openLink\": \"https://news.ycombinator.com/item?id={id}\"", "\"openLink\": \"https://10.0.0.1/item?id={id}\"", PluginPackageRefusal.InvalidOpenLink)]
    [TestCase("\"openLink\": \"https://news.ycombinator.com/item?id={id}\"", "\"openLink\": \"https://user@news.ycombinator.com/{id}\"", PluginPackageRefusal.InvalidOpenLink)]
    public void A_broken_rule_is_refused_with_its_reason(string from, string to, PluginPackageRefusal expected)
    {
        Refusal(from, to).ShouldBe(expected);
    }

    [TestCase("127.0.0.1", PluginPackageRefusal.InvalidHost)]
    [TestCase("localhost", PluginPackageRefusal.InvalidHost)]
    [TestCase("printer.local", PluginPackageRefusal.InvalidHost)]
    [TestCase("{user}", PluginPackageRefusal.InvalidHost)]
    [TestCase("Example.org", PluginPackageRefusal.InvalidHost)]
    [TestCase("example.org:8443", PluginPackageRefusal.InvalidHost)]
    public void A_route_host_must_be_a_fixed_public_host_or_the_host_field(string host, PluginPackageRefusal expected)
    {
        WithRoute(ItemRoute.Replace("hacker-news.firebaseio.com", host, StringComparison.Ordinal)).Refusal.ShouldBe(expected);
    }

    [TestCase("/v0/../item/{id}.json")]
    [TestCase("/v0/./item")]
    [TestCase("v0/item")]
    [TestCase("/v0//item")]
    [TestCase("/v0/item?x=1")]
    [TestCase("/v0/%2e%2e/item")]
    [TestCase("/v0/{id}/{id}")]
    [TestCase("/v0/x{id}")]
    [TestCase("/v0/{Id}")]
    public void A_bad_path_template_is_refused(string path)
    {
        WithRoute(ItemRoute.Replace("/v0/item/{id}.json", path, StringComparison.Ordinal)).Refusal.ShouldBe(PluginPackageRefusal.InvalidRoute);
    }

    [Test]
    public void A_get_route_takes_no_body_and_a_post_route_no_query()
    {
        WithRoute(ItemRoute.Replace("\"query\": []", "\"body\": []", StringComparison.Ordinal)).Refusal.ShouldBe(PluginPackageRefusal.InvalidRoute);
        Refusal("\"body\": [\"limit\"]", "\"query\": [\"limit\"]").ShouldBe(PluginPackageRefusal.InvalidRoute);
        WithRoute(ItemRoute.Replace("\"query\": []", "\"query\": [\"a\", \"a\"]", StringComparison.Ordinal)).Refusal
            .ShouldBe(PluginPackageRefusal.InvalidRoute);
    }

    [Test]
    public void Route_names_are_unique()
    {
        WithRoute(ItemRoute.Replace("\"name\": \"item\"", "\"name\": \"list\"", StringComparison.Ordinal)).Refusal
            .ShouldBe(PluginPackageRefusal.InvalidRoute);
    }

    [Test]
    public void A_body_auth_puts_the_secret_into_a_post_and_never_a_get()
    {
        var body = PluginZip.Manifest.Replace(BearerAuth, """ "auth": { "token": { "type": "body", "key": "i", "secret": "token" } }""", StringComparison.Ordinal);
        var onGet = body.Replace("\"query\": [], \"auth\": \"none\"", "\"query\": [], \"auth\": \"token\"", StringComparison.Ordinal);

        var accepted = Reader.Read(PluginZip.WithManifest(body));

        accepted.IsOk.ShouldBeTrue();
        accepted.Package.Manifest.Auth["token"].BodyKey.ShouldBe("i");
        Reader.Read(PluginZip.WithManifest(onGet)).Refusal.ShouldBe(PluginPackageRefusal.InvalidAuth);
    }

    [Test]
    public void Header_and_basic_auth_are_read()
    {
        var manifest = PluginZip.Manifest.Replace(
            BearerAuth,
            """ "auth": { "token": { "type": "header", "header": "X-Api-Key", "prefix": "Token ", "secret": "token" }, "basic": { "type": "basic", "user": "user", "secret": "token" } }""",
            StringComparison.Ordinal);

        var auth = Reader.Read(PluginZip.WithManifest(manifest)).Package!.Manifest.Auth;

        auth["token"].HeaderName.ShouldBe("X-Api-Key");
        auth["token"].HeaderPrefix.ShouldBe("Token ");
        auth["basic"].UserField.ShouldBe("user");
    }

    [Test]
    public void A_second_host_field_is_refused()
    {
        Refusal("{ \"key\": \"user\", \"type\": \"text\"", "{ \"key\": \"user\", \"type\": \"host\"").ShouldBe(PluginPackageRefusal.InvalidField);
    }

    [Test]
    public void An_open_link_on_the_host_field_has_no_fixed_host_and_builds_an_encoded_link()
    {
        var manifest = Reader.Read(PluginZip.WithManifest(PluginZip.Manifest.Replace(
            "\"openLink\": \"https://news.ycombinator.com/item?id={id}\"", "\"openLink\": \"https://{server}/notes/{conversation}/{id}\"",
            StringComparison.Ordinal))).Package!.Manifest;

        manifest.OpenLinkHost.ShouldBeNull();
        PluginOpenLink.Build(manifest.OpenLink!, manifest.HostField, "Social.Example", "a b", "c/d").ShouldBe("https://social.example/notes/c%2Fd/a%20b");
        PluginOpenLink.Build(manifest.OpenLink!, manifest.HostField, "10.0.0.1", "a", null).ShouldBeNull();
    }

    [Test]
    public void Placeholder_values_take_only_the_safe_characters_and_never_dot_segments()
    {
        PluginManifestRules.IsSegmentValue("abc-123_x.y~:@!$+=").ShouldBeTrue();
        PluginManifestRules.IsSegmentValue("..").ShouldBeFalse();
        PluginManifestRules.IsSegmentValue(".").ShouldBeFalse();
        PluginManifestRules.IsSegmentValue("a/b").ShouldBeFalse();
        PluginManifestRules.IsSegmentValue("a%2fb").ShouldBeFalse();
        PluginManifestRules.IsSegmentValue("a?b").ShouldBeFalse();
        PluginManifestRules.IsSegmentValue(string.Empty).ShouldBeFalse();
        PluginManifestRules.IsSegmentValue(new string('a', 201)).ShouldBeFalse();
    }
}
