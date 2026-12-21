// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;
using CogiArt.Auditus.Api.Infrastructure.ChannelPlugins;
using Shouldly;

namespace CogiArt.Auditus.Tests.ChannelPlugins;

/// <summary>
/// The package reader accepts exactly the package shape of design section 2 and refuses everything else with its fixed reason.
/// </summary>
[TestFixture]
public class PluginPackageReaderTests
{
    private static readonly PluginPackageReader Unkeyed = new(null, new PluginScriptShape());

    [Test]
    public void A_valid_package_is_read()
    {
        var zip = PluginZip.Valid();

        var result = Unkeyed.Read(zip);

        result.IsOk.ShouldBeTrue();
        var manifest = result.Package.Manifest;
        manifest.Id.ShouldBe("hacker-news");
        manifest.Version.ShouldBe("1.0.0");
        manifest.Fields.Select(field => field.Type).ShouldBe([PluginFieldType.Host, PluginFieldType.Text, PluginFieldType.Secret]);
        manifest.Routes[1].Method.ShouldBe(PluginRouteMethod.Post);
        manifest.Routes[1].UsesHostField.ShouldBeTrue();
        manifest.Auth["token"].Type.ShouldBe(PluginAuthType.Bearer);
        manifest.OpenLinkHost.ShouldBe("news.ycombinator.com");
        result.Package.Sha256.ShouldBe(Convert.ToHexStringLower(SHA256.HashData(zip)));
        result.Package.Sha256.ShouldBe(PluginPackageReader.HashOf(zip));
        result.Package.IsSigned.ShouldBeFalse();
        result.Package.Script.ShouldBe(PluginZip.Script);
        result.Package.ToString().ShouldNotContain("export");
    }

    [Test]
    public void Bytes_that_are_no_zip_are_refused()
    {
        Unkeyed.Read(Encoding.UTF8.GetBytes("not a zip at all")).Refusal.ShouldBe(PluginPackageRefusal.NotZip);
    }

    [Test]
    public void A_package_over_512_KiB_is_refused_before_it_is_opened()
    {
        Unkeyed.Read(new byte[(512 * 1024) + 1]).Refusal.ShouldBe(PluginPackageRefusal.TooLarge);
    }

    [Test]
    public void More_than_twenty_entries_are_refused()
    {
        var entries = PluginZip.ValidEntries().ToList();
        entries.AddRange(Enumerable.Range(0, 19).Select(index => KeyValuePair.Create($"extra{index}", new byte[] { 1 })));

        Unkeyed.Read(PluginZip.Build(entries)).Refusal.ShouldBe(PluginPackageRefusal.TooManyEntries);
    }

    [TestCase("../manifest.json")]
    [TestCase("/plugin.ts")]
    [TestCase("i18n\\de.json")]
    [TestCase("c:plugin.ts")]
    [TestCase("i18n/../x")]
    public void An_unsafe_entry_name_is_refused(string name)
    {
        var entries = PluginZip.ValidEntries().ToList();
        entries.Add(KeyValuePair.Create(name, new byte[] { 1 }));

        Unkeyed.Read(PluginZip.Build(entries)).Refusal.ShouldBe(PluginPackageRefusal.UnsafeEntry);
    }

    [Test]
    public void A_duplicate_entry_also_in_another_case_is_refused()
    {
        var entries = PluginZip.ValidEntries().ToList();
        entries.Add(KeyValuePair.Create("Plugin.js", Encoding.UTF8.GetBytes(PluginZip.Script)));
        var exact = PluginZip.ValidEntries().ToList();
        exact.Add(KeyValuePair.Create("plugin.js", Encoding.UTF8.GetBytes(PluginZip.Script)));

        Unkeyed.Read(PluginZip.Build(entries)).Refusal.ShouldBe(PluginPackageRefusal.UnsafeEntry);
        Unkeyed.Read(PluginZip.Build(exact)).Refusal.ShouldBe(PluginPackageRefusal.UnsafeEntry);
    }

    [TestCase("other.txt")]
    [TestCase("lib/helper.js")]
    [TestCase("i18n/es.json")]
    [TestCase("plugin.dll")]
    public void An_unknown_entry_is_refused(string name)
    {
        var entries = PluginZip.ValidEntries().ToList();
        entries.Add(KeyValuePair.Create(name, new byte[] { 1 }));

        Unkeyed.Read(PluginZip.Build(entries)).Refusal.ShouldBe(PluginPackageRefusal.UnknownEntry);
    }

    [Test]
    public void The_folder_entry_of_the_translations_and_the_optional_files_are_accepted()
    {
        var entries = PluginZip.ValidEntries().ToList();
        entries.Add(KeyValuePair.Create("i18n/", Array.Empty<byte>()));
        entries.Add(KeyValuePair.Create("plugin.ts", Encoding.UTF8.GetBytes("export {}")));
        entries.Add(KeyValuePair.Create("README.md", Encoding.UTF8.GetBytes("# Read me")));
        entries.Add(KeyValuePair.Create("LICENSE", Encoding.UTF8.GetBytes("licence")));

        Unkeyed.Read(PluginZip.Build(entries)).IsOk.ShouldBeTrue();
    }

    [Test]
    public void A_zip_bomb_is_refused_on_the_bytes_really_unpacked()
    {
        var entries = PluginZip.ValidEntries().ToList();
        entries.Add(KeyValuePair.Create("README.md", new byte[2 * 1024 * 1024]));
        var zip = PluginZip.Build(entries);

        zip.Length.ShouldBeLessThan(64 * 1024);
        Unkeyed.Read(zip).Refusal.ShouldBe(PluginPackageRefusal.TooLarge);
    }

    [Test]
    public void A_script_over_256_KiB_is_refused_and_a_large_source_too()
    {
        var script = PluginZip.ValidEntries();
        script["plugin.js"] = Encoding.UTF8.GetBytes(PluginZip.Script + new string(' ', 256 * 1024));
        var source = PluginZip.ValidEntries();
        source["plugin.ts"] = new byte[(256 * 1024) + 1];

        Unkeyed.Read(PluginZip.Build(script)).Refusal.ShouldBe(PluginPackageRefusal.ScriptTooLarge);
        Unkeyed.Read(PluginZip.Build(source)).Refusal.ShouldBe(PluginPackageRefusal.TooLarge);
    }

    [Test]
    public void A_missing_manifest_or_script_is_refused()
    {
        var noManifest = PluginZip.ValidEntries();
        noManifest.Remove("manifest.json");
        var noScript = PluginZip.ValidEntries();
        noScript.Remove("plugin.js");
        var badScript = PluginZip.ValidEntries();
        badScript["plugin.js"] = [0xC3, 0x28];

        Unkeyed.Read(PluginZip.Build(noManifest)).Refusal.ShouldBe(PluginPackageRefusal.ManifestMissing);
        Unkeyed.Read(PluginZip.Build(noScript)).Refusal.ShouldBe(PluginPackageRefusal.ScriptMissing);
        Unkeyed.Read(PluginZip.Build(badScript)).Refusal.ShouldBe(PluginPackageRefusal.ScriptMissing);
    }

    private static PluginPackageRefusal? ScriptRefusal(string script)
    {
        var entries = PluginZip.ValidEntries();
        entries["plugin.js"] = Encoding.UTF8.GetBytes(script);
        return Unkeyed.Read(PluginZip.Build(entries)).Refusal;
    }

    [Test]
    public void A_template_literal_without_expressions_is_read()
    {
        ScriptRefusal(PluginZip.Script + "export const t = `plain\\n text`;\n").ShouldBeNull();
    }

    [TestCase("const s = 'x'; export const t = `${s}`;")]
    [TestCase("const s = 'x'; export const t = `a${s}b${s}`;")]
    [TestCase("export const t = `${`x`}`;")]
    [TestCase("const tag = (a) => a; export const t = tag`plain`;")]
    [TestCase("export const t = String.raw`a\\b`;")]
    public void A_template_literal_with_an_expression_or_a_tag_is_refused(string code)
    {
        ScriptRefusal(PluginZip.Script + code + "\n").ShouldBe(PluginPackageRefusal.ScriptInvalid);
    }

    [TestCase("export function check(ctx) { return ; ")]
    [TestCase("export function check(ctx) { return `${ctx; }")]
    public void A_script_that_is_no_module_is_refused(string script)
    {
        ScriptRefusal(script).ShouldBe(PluginPackageRefusal.ScriptInvalid);
    }

    [Test]
    public void A_deeply_nested_script_is_refused_without_a_crash()
    {
        ScriptRefusal("export function check(ctx) { return " + new string('(', 50_000) + "1" + new string(')', 50_000) + "; }")
            .ShouldBe(PluginPackageRefusal.ScriptInvalid);
    }

    [Test]
    public void Translations_are_used_and_fall_back_to_the_manifest()
    {
        var entries = PluginZip.ValidEntries();
        entries["i18n/de.json"] = Encoding.UTF8.GetBytes("""{ "name": "Hacker-News-Beispiel", "fields": { "token": { "label": "Zugriffsschlüssel" } } }""");

        var package = Unkeyed.Read(PluginZip.Build(entries)).Package!;

        package.NameIn("de").ShouldBe("Hacker-News-Beispiel");
        package.DescriptionIn("de").ShouldBe("Replies to your posts");
        package.NameIn("fr").ShouldBe("Hacker News (example)");
        package.FieldsIn("de").Single(field => field.Key == "token").Label.ShouldBe("Zugriffsschlüssel");
        package.FieldsIn("de").Single(field => field.Key == "token").Help.ShouldBe("Where to get it");
    }

    [TestCase("""{ "fields": { "unknown": { "label": "x" } } }""")]
    [TestCase("""{ "name": "<b>bold</b>" }""")]
    [TestCase("""{ "name": "Mastodon" }""")]
    [TestCase("""{ "name": "SLACK" }""")]
    [TestCase("""{ "description": "Replies\u202E" }""")]
    [TestCase("""{ "title": "x" }""")]
    [TestCase("""[]""")]
    [TestCase("""{ "name": "x", "name": "y" }""")]
    public void A_bad_translation_is_refused(string json)
    {
        var entries = PluginZip.ValidEntries();
        entries["i18n/en.json"] = Encoding.UTF8.GetBytes(json);

        Unkeyed.Read(PluginZip.Build(entries)).Refusal.ShouldBe(PluginPackageRefusal.InvalidTranslation);
    }

    [Test]
    public void A_package_signed_with_the_key_is_signed_and_a_tampered_one_is_refused()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var reader = new PluginPackageReader(key.ExportSubjectPublicKeyInfo(), new PluginScriptShape());
        var entries = PluginZip.ValidEntries();
        entries["signature.sig"] = PluginSignature.Sign(PluginSignature.CanonicalBytes(entries), key);
        var tampered = new Dictionary<string, byte[]>(entries) { ["plugin.js"] = Encoding.UTF8.GetBytes(PluginZip.Script + "//") };

        reader.Read(PluginZip.Build(entries)).Package!.IsSigned.ShouldBeTrue();
        reader.Read(PluginZip.Build(tampered)).Refusal.ShouldBe(PluginPackageRefusal.SignatureInvalid);
        reader.Read(PluginZip.Valid()).Package!.IsSigned.ShouldBeFalse();
        Unkeyed.Read(PluginZip.Build(entries)).Package!.IsSigned.ShouldBeFalse();
    }

    [Test]
    public void A_signature_of_another_key_is_refused()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var entries = PluginZip.ValidEntries();
        entries["signature.sig"] = PluginSignature.Sign(PluginSignature.CanonicalBytes(entries), other);

        new PluginPackageReader(key.ExportSubjectPublicKeyInfo(), new PluginScriptShape()).Read(PluginZip.Build(entries)).Refusal
            .ShouldBe(PluginPackageRefusal.SignatureInvalid);
    }

    [Test]
    public void The_canonical_bytes_list_the_entries_sorted_with_their_hashes_without_the_signature()
    {
        var entries = new Dictionary<string, byte[]> { ["plugin.js"] = [1], ["manifest.json"] = [2], ["signature.sig"] = [3] };

        var text = Encoding.UTF8.GetString(PluginSignature.CanonicalBytes(entries));

        text.ShouldBe("manifest.json\n" + Convert.ToHexStringLower(SHA256.HashData(new byte[] { 2 })) + "\n"
            + "plugin.js\n" + Convert.ToHexStringLower(SHA256.HashData(new byte[] { 1 })) + "\n");
    }

    [Test]
    public void The_shipped_key_file_is_empty_or_holds_a_p256_public_key()
    {
        if (PluginSigningKey.Embedded() is not { } publicKey)
        {
            return;
        }

        using var key = ECDsa.Create();
        key.ImportSubjectPublicKeyInfo(publicKey, out var read);
        read.ShouldBe(publicKey.Length);
        key.ExportParameters(includePrivateParameters: false).Curve.Oid.Value.ShouldBe(ECCurve.NamedCurves.nistP256.Oid.Value);
    }

    [Test]
    public void Every_refusal_has_its_fixed_wire_word()
    {
        var words = Enum.GetValues<PluginPackageRefusal>().Select(PluginPackageRefusalWords.Of).ToList();

        words.ShouldBe(
        [
            "notZip", "tooLarge", "tooManyEntries", "unsafeEntry", "unknownEntry", "manifestMissing", "manifestInvalid", "scriptMissing",
            "scriptTooLarge", "formatUnsupported", "typeLanguage", "typeUnknown", "apiTooNew", "invalidId", "invalidVersion", "invalidText",
            "invalidField", "invalidRoute", "invalidHost", "invalidAuth", "invalidOpenLink", "invalidTranslation", "signatureInvalid",
            "fieldInUse", "hashMismatch", "scriptInvalid",
        ]);
    }
}
