// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Hosting;
using CogiArt.Auditus.Api.Application.Constants;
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
/// <c>--check-key-ring</c> answers before and after it, the next start, and an exchange of the certificate in between.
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
