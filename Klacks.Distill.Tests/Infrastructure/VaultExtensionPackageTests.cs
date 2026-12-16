// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Vault;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Where the packed vault extensions are found: the fixed file name of each browser family in the default folder relative to the
/// content root (where the release puts them), in an absolute folder as it is, and nothing when no file lies there or the folder is
/// empty.
/// </summary>
[TestFixture]
public class VaultExtensionPackageTests
{
    private string _root = null!;

    [SetUp]
    public void SetUp() => _root = Directory.CreateTempSubdirectory("distill-content-root-").FullName;

    [TearDown]
    public void TearDown() => Directory.Delete(_root, recursive: true);

    [TestCase(VaultExtensionTarget.Chromium, "distill-channel-vault-chromium.zip")]
    [TestCase(VaultExtensionTarget.Firefox, "distill-channel-vault-firefox.zip")]
    public void The_default_folder_is_resolved_against_the_content_root_with_the_fixed_name_of_the_family(
        VaultExtensionTarget target, string fileName)
    {
        var expected = Path.Combine(_root, VaultExtensionOptions.DefaultFolder, fileName);
        Directory.CreateDirectory(Path.GetDirectoryName(expected)!);
        File.WriteAllBytes(expected, [1]);

        Package(new VaultExtensionOptions()).FindPath(target).ShouldBe(Path.GetFullPath(expected));
    }

    [Test]
    public void An_absolute_folder_is_taken_as_it_is_and_one_family_does_not_find_the_other()
    {
        var elsewhere = Directory.CreateTempSubdirectory("distill-package-").FullName;
        try
        {
            var file = Path.Combine(elsewhere, VaultExtensionOptions.FirefoxFileName);
            File.WriteAllBytes(file, [1]);

            var package = Package(new VaultExtensionOptions { Folder = elsewhere });
            package.FindPath(VaultExtensionTarget.Firefox).ShouldBe(file);
            package.FindPath(VaultExtensionTarget.Chromium).ShouldBeNull();
        }
        finally
        {
            Directory.Delete(elsewhere, recursive: true);
        }
    }

    [TestCase("")]
    [TestCase(" ")]
    [TestCase(VaultExtensionOptions.DefaultFolder)]
    public void Nothing_is_found_without_a_file_or_without_a_folder(string folder)
    {
        var package = Package(new VaultExtensionOptions { Folder = folder });

        package.FindPath(VaultExtensionTarget.Chromium).ShouldBeNull();
        package.FindPath(VaultExtensionTarget.Firefox).ShouldBeNull();
    }

    private VaultExtensionPackage Package(VaultExtensionOptions options) =>
        new(Options.Create(options), new HostingEnvironment { ContentRootPath = _root });
}
