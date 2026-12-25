// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using CogiArt.Common.Api.Hosting;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Infrastructure.Security;
using CogiArt.Auditus.Api.Presentation.Hosting;
using CogiArt.Auditus.Tests.Integration;
using Microsoft.AspNetCore.DataProtection.XmlEncryption;
using Microsoft.AspNetCore.HostFiltering;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The key ring around a start in the server mode. A first start (certificate, empty key ring) that the library's start check refuses for
/// a reason outside the key ring (a resolved host filter that allows every host) writes no key; the first start it accepts writes one,
/// encrypted with the certificate. What <c>--check-key-ring</c> answers before and after each of them, and after an exchange of the
/// certificate. And an established installation, with a value stored under its key: a start with a wrong certificate is refused and
/// changes nothing in the folder, so the old certificate opens everything again; a key of another certificate that an earlier release
/// left in the folder blocks the ring until it is moved out.
/// </summary>
[TestFixture]
[NonParallelizable]
[Category(LinuxServerCategory.Name)]
public class StartCheckKeyRingTests
{
    private const string ProxyNetwork = "172.30.0.0/24";
    private const string AnyHost = "*";
    private const string ModeArgument = "--Auditus:Deployment:Mode=Internet";
    private const string KeyFilePattern = "key-*.xml";
    private const string EncryptedSecretElement = "<encryptedSecret";
    private const string PlainSecretElement = "<masterKey";
    private const string StoredSecret = "stored mailbox password";
    private const int RefusedStartsInARow = 3;

    private static readonly (string Answer, int Code) Yes = (KeyRingCheckCommandLine.Yes, KeyRingCheckCommandLine.SucceededExitCode);
    private static readonly (string Answer, int Code) No = (KeyRingCheckCommandLine.No, KeyRingCheckCommandLine.FailedExitCode);
    private static readonly (string Answer, int Code) Empty = (KeyRingCheckCommandLine.Empty, KeyRingCheckCommandLine.EmptyExitCode);

    private string _folder = null!;
    private string _keyRing = null!;
    private Dictionary<string, string?> _settings = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _folder = Path.Combine(Path.GetTempPath(), $"auditus-start-keys-{Guid.NewGuid():N}");
        _keyRing = Path.Combine(_folder, "keyring");
        _settings = SettingsWithNewCertificate(_folder);
    }

    [TearDown]
    public async Task TearDown()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Test]
    public void A_refused_first_start_writes_no_key()
    {
        StartRefusedByHostFilter();

        KeyFiles().ShouldBeEmpty();
    }

    [Test]
    public void The_first_accepted_start_writes_one_key_encrypted_with_the_certificate()
    {
        StartRefusedByHostFilter();

        StartAccepted(_settings);

        var key = File.ReadAllText(KeyFiles().ShouldHaveSingleItem());
        key.ShouldContain(EncryptedSecretElement);
        key.ShouldContain(nameof(EncryptedXmlDecryptor));
        key.ShouldNotContain(PlainSecretElement);
    }

    [Test]
    public async Task The_key_ring_check_answers_empty_until_a_start_is_accepted_and_yes_after_it()
    {
        (await CheckAsync(_settings)).ShouldBe(Empty);

        StartRefusedByHostFilter();

        (await CheckAsync(_settings)).ShouldBe(Empty);

        StartAccepted(_settings);

        (await CheckAsync(_settings)).ShouldBe(Yes);
    }

    [Test]
    public async Task An_exchanged_certificate_is_refused_without_a_new_key_until_the_key_files_are_moved_out()
    {
        StartAccepted(_settings);
        var first = KeyFiles();
        first.ShouldHaveSingleItem();
        var exchanged = SettingsWithNewCertificate(Path.Combine(_folder, "exchanged"));

        (await CheckAsync(exchanged)).ShouldBe(No);
        StartRefusedByKeyRing(exchanged);

        KeyFiles().ShouldBe(first);
        (await CheckAsync(_settings)).ShouldBe(Yes);

        MoveAside(first);
        StartAccepted(exchanged);

        KeyFiles().ShouldHaveSingleItem().ShouldNotBe(first[0]);
        (await CheckAsync(exchanged)).ShouldBe(Yes);
    }

    [Test]
    public async Task An_established_server_reads_its_secrets_again_as_soon_as_the_old_certificate_is_back()
    {
        var stored = StartAndProtect(_settings, StoredSecret);
        var own = KeyFiles().ShouldHaveSingleItem();
        var content = await File.ReadAllBytesAsync(own);

        StartRefusedByKeyRing(SettingsWithNewCertificate(Path.Combine(_folder, "wrong")));

        KeyFiles().ShouldHaveSingleItem().ShouldBe(own);
        (await File.ReadAllBytesAsync(own)).ShouldBe(content);
        (await CheckAsync(_settings)).ShouldBe(Yes);
        StartAndUnprotect(_settings, stored).ShouldBe(StoredSecret);
    }

    [Test]
    public async Task A_key_of_another_certificate_left_by_an_earlier_release_blocks_the_ring_until_only_that_file_is_moved_out()
    {
        var stored = StartAndProtect(_settings, StoredSecret);
        var own = KeyFiles().ShouldHaveSingleItem();
        var stray = CopyInKeyOfAnotherCertificate();
        var both = KeyFiles();
        both.Count.ShouldBe(2);

        (await CheckAsync(_settings)).ShouldBe(No);
        StartRefusedByKeyRing(_settings);
        KeyFiles().ShouldBe(both);

        MoveAside([stray]);

        StartAndUnprotect(_settings, stored).ShouldBe(StoredSecret);
        KeyFiles().ShouldHaveSingleItem().ShouldBe(own);
        (await CheckAsync(_settings)).ShouldBe(Yes);

        MoveAside([own]);

        Should.Throw<CryptographicException>(() => StartAndUnprotect(_settings, stored));
    }

    [Test]
    public void Repeated_starts_with_a_wrong_certificate_add_no_key_and_the_old_certificate_starts_again()
    {
        var stored = StartAndProtect(_settings, StoredSecret);
        var wrong = SettingsWithNewCertificate(Path.Combine(_folder, "wrong"));

        KeyFileCountsOfRefusedStarts(wrong).ShouldBe([1, 1, 1]);

        StartAndUnprotect(_settings, stored).ShouldBe(StoredSecret);
    }

    private List<int> KeyFileCountsOfRefusedStarts(IReadOnlyDictionary<string, string?> settings)
    {
        var counts = new List<int>();
        for (var start = 0; start < RefusedStartsInARow; start++)
        {
            StartRefusedByKeyRing(settings);
            counts.Add(KeyFiles().Count);
        }

        return counts;
    }

    private string CopyInKeyOfAnotherCertificate()
    {
        var otherRing = Path.Combine(_folder, "other-keyring");
        StartAccepted(SettingsWithNewCertificate(Path.Combine(_folder, "other")), otherRing);
        var key = Directory.EnumerateFiles(otherRing, KeyFilePattern).ToList().ShouldHaveSingleItem();
        var copy = Path.Combine(_keyRing, Path.GetFileName(key));
        File.Copy(key, copy);
        return copy;
    }

    private void MoveAside(IEnumerable<string> files)
    {
        var aside = Directory.CreateDirectory(Path.Combine(_folder, "aside")).FullName;
        foreach (var file in files)
        {
            File.Move(file, Path.Combine(aside, Path.GetFileName(file)));
        }
    }

    private static Dictionary<string, string?> SettingsWithNewCertificate(string folder) =>
        InternetModeApiTests.InternetSettings(Path.Combine(folder, SetupCodeRules.FileName), ProxyNetwork);

    private void StartRefusedByHostFilter()
    {
        using var factory = new AuditusApiFactory(
            overrides: services => services.PostConfigure<HostFilteringOptions>(filtering => filtering.AllowedHosts = [AnyHost]),
            keyRingPath: _keyRing,
            settings: _settings);

        Should.Throw<Exception>(() => factory.CreateClient()).ToString()
            .ShouldContain(KcHostingConfigurationCheck.ResolvedAllowedHostsProblem);
    }

    private void StartRefusedByKeyRing(IReadOnlyDictionary<string, string?> settings) =>
        Should.Throw<Exception>(() => StartAccepted(settings)).ToString().ShouldContain(KcKeyRingCheck.RoundTripProblem);

    private void StartAccepted(IReadOnlyDictionary<string, string?> settings, string? keyRing = null)
    {
        using var factory = new AuditusApiFactory(keyRingPath: keyRing ?? _keyRing, settings: settings);
        using var client = factory.CreateClient();
    }

    private string StartAndProtect(IReadOnlyDictionary<string, string?> settings, string plainText)
    {
        using var factory = new AuditusApiFactory(keyRingPath: _keyRing, settings: settings);
        using var client = factory.CreateClient();
        return factory.Services.GetRequiredService<ISecretProtector>().Protect(plainText);
    }

    private string StartAndUnprotect(IReadOnlyDictionary<string, string?> settings, string protectedText)
    {
        using var factory = new AuditusApiFactory(keyRingPath: _keyRing, settings: settings);
        using var client = factory.CreateClient();
        return factory.Services.GetRequiredService<ISecretProtector>().Unprotect(protectedText);
    }

    private async Task<(string Answer, int Code)> CheckAsync(IReadOnlyDictionary<string, string?> settings)
    {
        await using var output = new StringWriter();
        var code = await KeyRingCheckCommandLine.RunAsync(
            [
                KeyRingCheckCommandLine.CheckSwitch,
                ModeArgument,
                $"--{DataProtectionSetup.KeyRingPathKey}={_keyRing}",
                $"--{DataProtectionSetup.CertificatePathKey}={settings[DataProtectionSetup.CertificatePathKey]}",
            ],
            output);
        return (output.ToString().TrimEnd(), code);
    }

    private List<string> KeyFiles() =>
        Directory.Exists(_keyRing) ? Directory.EnumerateFiles(_keyRing, KeyFilePattern).Order(StringComparer.Ordinal).ToList() : [];
}
