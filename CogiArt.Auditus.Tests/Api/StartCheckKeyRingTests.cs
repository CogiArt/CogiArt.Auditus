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
/// The key ring around a first start in the server mode (certificate, empty key ring) that the library's start check refuses for a reason
/// outside the key ring (a resolved host filter that allows every host): what the refused start leaves in the folder, what
/// <c>--check-key-ring</c> answers before and after it, the next start, and an exchange of the certificate in between. And an established
/// installation, with a value stored under its key, that is started once with a wrong certificate and then gets the old one back.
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
    public void A_refused_first_start_leaves_one_key_encrypted_with_the_certificate()
    {
        StartRefusedByHostFilter();

        var key = File.ReadAllText(KeyFiles().ShouldHaveSingleItem());
        key.ShouldContain(EncryptedSecretElement);
        key.ShouldContain(nameof(EncryptedXmlDecryptor));
        key.ShouldNotContain(PlainSecretElement);
    }

    [Test]
    public void The_next_start_without_the_refused_setting_gets_through_with_the_same_key()
    {
        StartRefusedByHostFilter();
        var before = KeyFiles();

        StartAccepted(_settings);

        KeyFiles().ShouldBe(before);
    }

    [Test]
    public async Task The_key_ring_check_answers_empty_before_the_first_start_and_yes_after_the_refused_one()
    {
        (await CheckAsync(_settings)).ShouldBe((KeyRingCheckCommandLine.Empty, KeyRingCheckCommandLine.EmptyExitCode));

        StartRefusedByHostFilter();

        (await CheckAsync(_settings)).ShouldBe((KeyRingCheckCommandLine.Yes, KeyRingCheckCommandLine.SucceededExitCode));
    }

    [Test]
    public async Task An_exchanged_certificate_blocks_the_ring_until_the_key_files_are_moved_out()
    {
        StartRefusedByHostFilter();
        var first = KeyFiles();
        var exchanged = SettingsWithNewCertificate(Path.Combine(_folder, "exchanged"));
        var no = (KeyRingCheckCommandLine.No, KeyRingCheckCommandLine.FailedExitCode);

        (await CheckAsync(exchanged)).ShouldBe(no);
        KeyFiles().ShouldBe(first);

        Should.Throw<Exception>(() => StartAccepted(exchanged)).ToString().ShouldContain(KcKeyRingCheck.RoundTripProblem);
        KeyFiles().Count.ShouldBe(2);
        (await CheckAsync(_settings)).ShouldBe(no);

        var aside = Directory.CreateDirectory(Path.Combine(_folder, "aside")).FullName;
        foreach (var file in KeyFiles())
        {
            File.Move(file, Path.Combine(aside, Path.GetFileName(file)));
        }

        StartAccepted(exchanged);

        KeyFiles().ShouldHaveSingleItem();
        (await CheckAsync(exchanged)).ShouldBe((KeyRingCheckCommandLine.Yes, KeyRingCheckCommandLine.SucceededExitCode));
    }

    [Test]
    public async Task An_established_server_reads_its_secrets_again_once_only_the_stray_key_is_moved_beside_the_ring()
    {
        var stored = StartAndProtect(_settings, StoredSecret);
        var older = KeyFiles().ShouldHaveSingleItem();
        var wrong = SettingsWithNewCertificate(Path.Combine(_folder, "wrong"));

        Should.Throw<Exception>(() => StartAccepted(wrong)).ToString().ShouldContain(KcKeyRingCheck.RoundTripProblem);
        var stray = KeyFiles().Where(file => file != older).ToList().ShouldHaveSingleItem();

        (await CheckAsync(_settings)).ShouldBe((KeyRingCheckCommandLine.No, KeyRingCheckCommandLine.FailedExitCode));
        Should.Throw<Exception>(() => StartAccepted(_settings)).ToString().ShouldContain(KcKeyRingCheck.RoundTripProblem);
        var further = KeyFiles().Where(file => file != older && file != stray).ToList().ShouldHaveSingleItem();

        var aside = Directory.CreateDirectory(Path.Combine(_folder, "aside")).FullName;
        File.Move(stray, Path.Combine(aside, Path.GetFileName(stray)));

        StartAndUnprotect(_settings, stored).ShouldBe(StoredSecret);
        KeyFiles().ShouldBe(new[] { older, further }.Order(StringComparer.Ordinal).ToList());
        (await CheckAsync(_settings)).ShouldBe((KeyRingCheckCommandLine.Yes, KeyRingCheckCommandLine.SucceededExitCode));

        File.Move(older, Path.Combine(aside, Path.GetFileName(older)));

        Should.Throw<CryptographicException>(() => StartAndUnprotect(_settings, stored));
    }

    [Test]
    public void Repeated_refused_starts_add_one_key_under_the_wrong_certificate_and_one_under_the_old_one()
    {
        StartAndProtect(_settings, StoredSecret);
        var wrong = SettingsWithNewCertificate(Path.Combine(_folder, "wrong"));

        KeyFileCountsOfRefusedStarts(wrong).ShouldBe([2, 2, 2]);
        KeyFileCountsOfRefusedStarts(_settings).ShouldBe([3, 3, 3]);
    }

    private List<int> KeyFileCountsOfRefusedStarts(IReadOnlyDictionary<string, string?> settings)
    {
        var counts = new List<int>();
        for (var start = 0; start < RefusedStartsInARow; start++)
        {
            Should.Throw<Exception>(() => StartAccepted(settings)).ToString().ShouldContain(KcKeyRingCheck.RoundTripProblem);
            counts.Add(KeyFiles().Count);
        }

        return counts;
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

    private void StartAccepted(IReadOnlyDictionary<string, string?> settings)
    {
        using var factory = new AuditusApiFactory(keyRingPath: _keyRing, settings: settings);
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
