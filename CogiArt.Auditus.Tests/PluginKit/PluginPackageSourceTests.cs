// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;
using CogiArt.Auditus.Api.Infrastructure.ChannelPlugins;
using CogiArt.Auditus.PluginKit.Cli.Packaging;
using Shouldly;

namespace CogiArt.Auditus.Tests.PluginKit;

/// <summary>
/// A committed package must equal its readable source and its index entry. plugin.js cannot be rebuilt here (no Node in the tests),
/// so what is proved is: plugin.ts, the manifest, the translations, README and LICENSE are the source files, the version agrees
/// everywhere, the ZIP is in the canonical reproducible form, and the index hash and size are those of the file.
/// </summary>
[TestFixture]
public class PluginPackageSourceTests
{
    private static readonly string[] CopiedFiles = ["manifest.json", "README.md", "LICENSE"];

    [TestCaseSource(typeof(PluginPackageCatalogue), nameof(PluginPackageCatalogue.PackageCases))]
    public void The_index_describes_the_file(PluginIndexEntry entry)
    {
        var bytes = File.ReadAllBytes(PluginPackageCatalogue.ZipOf(entry));

        entry.Download.ShouldBe($"{entry.Id}-{entry.Version}.zip");
        entry.Sha256.ShouldBe(PluginPackageReader.HashOf(bytes));
        entry.Size.ShouldBe(bytes.LongLength);
        entry.Signed.ShouldBe(PackageFiles.ReadZip(bytes).ContainsKey(PackageFiles.SignatureEntry));
    }

    [TestCaseSource(typeof(PluginPackageCatalogue), nameof(PluginPackageCatalogue.PackageCases))]
    public void The_package_holds_its_readable_source(PluginIndexEntry entry)
    {
        var loaded = PackageSource.Check(File.ReadAllBytes(PluginPackageCatalogue.ZipOf(entry)), []);
        var source = PluginPackageCatalogue.SourceOf(entry.Id);

        loaded.Package.Manifest.Id.ShouldBe(entry.Id);
        loaded.Package.Manifest.Version.ShouldBe(entry.Version);
        Normalised(Path.Combine(source, "src", "plugin.ts")).ShouldBe(loaded.Entries["plugin.ts"]);
        foreach (var name in CopiedFiles)
        {
            Normalised(Path.Combine(source, name)).ShouldBe(loaded.Entries[name], name);
        }

        var translations = Directory.EnumerateFiles(Path.Combine(source, "i18n")).Select(Path.GetFileName).Order(StringComparer.Ordinal).ToList();
        loaded.Entries.Keys.Where(name => name.StartsWith("i18n/", StringComparison.Ordinal)).Select(name => name[5..]).Order(StringComparer.Ordinal)
            .ShouldBe(translations!);
        foreach (var translation in translations)
        {
            Normalised(Path.Combine(source, "i18n", translation!)).ShouldBe(loaded.Entries["i18n/" + translation], translation);
        }
    }

    [TestCaseSource(typeof(PluginPackageCatalogue), nameof(PluginPackageCatalogue.PackageCases))]
    public void The_zip_is_in_the_canonical_reproducible_form(PluginIndexEntry entry)
    {
        var bytes = File.ReadAllBytes(PluginPackageCatalogue.ZipOf(entry));

        StoredZipWriter.Build(PackageFiles.ReadZip(bytes)).ShouldBe(bytes);
    }

    [TestCaseSource(typeof(PluginPackageCatalogue), nameof(PluginPackageCatalogue.PackageCases))]
    public void A_signature_in_a_committed_package_belongs_to_the_built_in_key(PluginIndexEntry entry)
    {
        var entries = PackageFiles.ReadZip(File.ReadAllBytes(PluginPackageCatalogue.ZipOf(entry)));
        if (!entries.Remove(PackageFiles.SignatureEntry, out var signature))
        {
            Assert.Pass("The package carries no signature.");
        }

        var key = PluginSigningKey.Embedded().ShouldNotBeNull();
        PluginSignature.Verifies(PluginSignature.CanonicalBytes(entries), signature!, key).ShouldBeTrue();
    }

    [Test]
    public void Every_zip_in_the_folder_is_in_the_index_and_back()
    {
        var zips = Directory.EnumerateFiles(PluginPackageCatalogue.PackagesRoot, "*.zip").Select(Path.GetFileName).Order(StringComparer.Ordinal);

        zips.ShouldBe(PluginPackageCatalogue.Index().Select(entry => entry.Download).Order(StringComparer.Ordinal));
    }

    [Test]
    public void The_same_entries_in_another_order_give_the_same_bytes()
    {
        var one = new Dictionary<string, byte[]> { ["b.txt"] = [1, 2], ["a.txt"] = [3] };
        var other = new Dictionary<string, byte[]> { ["a.txt"] = [3], ["b.txt"] = [1, 2] };

        StoredZipWriter.Build(one).ShouldBe(StoredZipWriter.Build(other));
    }

    [Test]
    public void Line_ends_do_not_change_the_packed_bytes()
    {
        PackageFiles.NormaliseLineEnds("a\r\nb\r\n"u8.ToArray()).ShouldBe("a\nb\n"u8.ToArray());
        SHA256.HashData(PackageFiles.NormaliseLineEnds("a\r\n"u8.ToArray())).ShouldBe(SHA256.HashData("a\n"u8.ToArray()));
    }

    private static byte[] Normalised(string path) => PackageFiles.NormaliseLineEnds(File.ReadAllBytes(path));
}
