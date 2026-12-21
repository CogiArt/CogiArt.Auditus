// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Mime;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Tests.Integration;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The download of the vault extension on the real server: the signed-in owner gets the packed Chromium or Firefox extension of the
/// installed release as an attachment named for its browser family, without a session or with a device token of the extension it is
/// 401, a target word outside the allowlist (another spelling, a number, a path) is 404, and an installation without the packed files
/// (a development checkout) answers 404.
/// </summary>
[TestFixture]
public class VaultExtensionDownloadApiTests
{
    private const string ChromiumPath = "/api/vault/extension/chromium";
    private const string FirefoxPath = "/api/vault/extension/firefox";
    private const string FolderKey = VaultExtensionOptions.SectionName + ":" + nameof(VaultExtensionOptions.Folder);
    private const string ChromiumFileName = "auditus-channel-vault-chromium.zip";
    private const string FirefoxFileName = "auditus-channel-vault-firefox.zip";
    private const string Attachment = "attachment";
    private const string NoStore = "no-store";
    private static readonly byte[] ChromiumBytes = [0x50, 0x4b, 0x03, 0x04, 0x14, 0x00, 0x00, 0x00, 0x08, 0x01];
    private static readonly byte[] FirefoxBytes = [0x50, 0x4b, 0x03, 0x04, 0x14, 0x00, 0x00, 0x00, 0x08, 0x02];

    private string _folder = null!;
    private AuditusApiFactory _withPackage = null!;
    private AuditusApiFactory _withoutPackage = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _folder = Directory.CreateTempSubdirectory("auditus-vault-extension-").FullName;
        await File.WriteAllBytesAsync(Path.Combine(_folder, ChromiumFileName), ChromiumBytes);
        await File.WriteAllBytesAsync(Path.Combine(_folder, FirefoxFileName), FirefoxBytes);
        _withPackage = AuditusApiFactory.StartOnKestrel(settings: new Dictionary<string, string?> { [FolderKey] = _folder });
        _withoutPackage = AuditusApiFactory.StartOnKestrel(
            settings: new Dictionary<string, string?> { [FolderKey] = Path.Combine(_folder, "missing") });
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _withPackage.Dispose();
        _withoutPackage.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [TestCase(ChromiumPath, ChromiumFileName)]
    [TestCase(FirefoxPath, FirefoxFileName)]
    public async Task The_signed_in_owner_gets_the_packed_extension_of_a_browser_family_as_an_attachment_that_is_never_cached(
        string path, string fileName)
    {
        using var owner = await _withPackage.CreateSignedInClientAsync();

        var response = await owner.GetAsync(path);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.ShouldBe(MediaTypeNames.Application.Zip);
        response.Content.Headers.ContentDisposition?.DispositionType.ShouldBe(Attachment);
        response.Content.Headers.ContentDisposition?.FileName?.Trim('"').ShouldBe(fileName);
        response.Headers.CacheControl?.ToString().ShouldContain(NoStore);
        (await response.Content.ReadAsByteArrayAsync()).ShouldBe(path == ChromiumPath ? ChromiumBytes : FirefoxBytes);
    }

    [TestCase("/api/vault/extension")]
    [TestCase("/api/vault/extension/Chromium")]
    [TestCase("/api/vault/extension/FIREFOX")]
    [TestCase("/api/vault/extension/0")]
    [TestCase("/api/vault/extension/1")]
    [TestCase("/api/vault/extension/edge")]
    [TestCase("/api/vault/extension/auditus-channel-vault-chromium.zip")]
    [TestCase("/api/vault/extension/..%2Fappsettings.json")]
    public async Task A_target_outside_the_allowlist_is_404(string path)
    {
        using var owner = await _withPackage.CreateSignedInClientAsync();

        (await owner.GetAsync(path)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Without_a_session_or_with_a_device_token_it_is_401()
    {
        using var anonymous = _withPackage.CreateGuardedClient();
        (await anonymous.GetAsync(ChromiumPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.GetAsync(FirefoxPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        using var extension = VaultApiTestSupport.CreateExtensionClient(_withPackage);
        var plainKey = await VaultApiTestSupport.PairAsync(extension);
        var response = await extension.SendAsync(VaultApiTestSupport.Request(HttpMethod.Get, ChromiumPath, plainKey));
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task An_installation_without_the_packed_extensions_answers_404()
    {
        using var owner = await _withoutPackage.CreateSignedInClientAsync();

        (await owner.GetAsync(ChromiumPath)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await owner.GetAsync(FirefoxPath)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
