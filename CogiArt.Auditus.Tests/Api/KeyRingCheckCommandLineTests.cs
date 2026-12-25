// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Xml.Linq;
using CogiArt.Auditus.Api.Infrastructure.Security;
using CogiArt.Auditus.Api.Presentation.Hosting;
using CogiArt.Auditus.Tests.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// <c>--check-key-ring</c> (<see cref="KeyRingCheckCommandLine"/>): the answer is <c>yes</c>, <c>empty</c> or <c>no</c> and nothing else,
/// the check never writes a key, and it refuses a key ring this program could not use in the internet mode. A ring whose only key has
/// expired is <c>yes</c> when the certificate opens that key, otherwise <c>no</c>. No database and no listener.
/// </summary>
[TestFixture]
[Category(LinuxServerCategory.Name)]
public class KeyRingCheckCommandLineTests
{
    private const string ModeArgument = "--Auditus:Deployment:Mode=Internet";
    private const string Purpose = "key ring check test";
    private const string KeyFilePattern = "key-*.xml";
    private const string PlainKeyFile = "key-00000000-0000-0000-0000-000000000000.xml";
    private const string PlainKeyContent = "<key><descriptor /></key>";
    private const string ExpirationDateElement = "expirationDate";
    private const string RoundTripDateFormat = "O";
    private const int ExpiredSinceDays = 1;

    private string _folder = null!;
    private string _keyRing = null!;
    private string _certificate = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(Path.GetTempPath(), $"auditus-keycheck-{Guid.NewGuid():N}");
        _keyRing = Path.Combine(_folder, "keyring");
        _certificate = TestKeyRingCertificate.Write(_folder);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Test]
    public async Task A_missing_key_ring_folder_is_empty_and_gets_no_key()
    {
        var (code, output) = await CheckAsync(_keyRing, _certificate);

        output.ShouldBe(KeyRingCheckCommandLine.Empty);
        code.ShouldBe(KeyRingCheckCommandLine.EmptyExitCode);
        KeyFiles().ShouldBeEmpty();
    }

    [Test]
    public async Task A_key_ring_folder_without_keys_is_empty_and_stays_empty()
    {
        Directory.CreateDirectory(_keyRing);

        var (code, output) = await CheckAsync(_keyRing, _certificate);

        output.ShouldBe(KeyRingCheckCommandLine.Empty);
        code.ShouldBe(KeyRingCheckCommandLine.EmptyExitCode);
        KeyFiles().ShouldBeEmpty();
    }

    [Test]
    public async Task A_key_ring_of_this_certificate_is_yes_and_gets_no_new_key()
    {
        WriteKey(_certificate);
        var before = KeyFiles();

        var (code, output) = await CheckAsync(_keyRing, _certificate);

        output.ShouldBe(KeyRingCheckCommandLine.Yes);
        code.ShouldBe(KeyRingCheckCommandLine.SucceededExitCode);
        KeyFiles().ShouldBe(before);
    }

    [Test]
    public async Task A_key_ring_the_configured_certificate_cannot_open_is_no_and_gets_no_new_key()
    {
        WriteKey(_certificate);
        var before = KeyFiles();
        var other = TestKeyRingCertificate.Write(Path.Combine(_folder, "other"));

        var (code, output) = await CheckAsync(_keyRing, other);

        output.ShouldBe(KeyRingCheckCommandLine.No);
        code.ShouldBe(KeyRingCheckCommandLine.FailedExitCode);
        KeyFiles().ShouldBe(before);
    }

    [Test]
    public async Task An_expired_key_the_certificate_opens_is_yes_and_the_folder_stays_as_it_is()
    {
        WriteExpiredKey(_certificate);
        var before = KeyFileContents();

        var (code, output) = await CheckAsync(_keyRing, _certificate);

        output.ShouldBe(KeyRingCheckCommandLine.Yes);
        code.ShouldBe(KeyRingCheckCommandLine.SucceededExitCode);
        KeyFileContents().ShouldBe(before);
    }

    [Test]
    public async Task An_expired_key_the_certificate_cannot_open_is_no_and_the_folder_stays_as_it_is()
    {
        WriteExpiredKey(_certificate);
        var before = KeyFileContents();
        var other = TestKeyRingCertificate.Write(Path.Combine(_folder, "other"));

        var (code, output) = await CheckAsync(_keyRing, other);

        output.ShouldBe(KeyRingCheckCommandLine.No);
        code.ShouldBe(KeyRingCheckCommandLine.FailedExitCode);
        KeyFileContents().ShouldBe(before);
    }

    [Test]
    public async Task A_key_that_no_certificate_protects_is_no()
    {
        Directory.CreateDirectory(_keyRing);
        File.WriteAllText(Path.Combine(_keyRing, PlainKeyFile), PlainKeyContent);

        (await CheckAsync(_keyRing, _certificate)).Output.ShouldBe(KeyRingCheckCommandLine.No);
    }

    [Test]
    public async Task A_relative_key_ring_folder_is_no()
    {
        (await CheckAsync("keyring", _certificate)).Output.ShouldBe(KeyRingCheckCommandLine.No);
    }

    [Test]
    public async Task A_missing_certificate_file_is_no()
    {
        (await CheckAsync(_keyRing, Path.Combine(_folder, "missing.pfx"))).Output.ShouldBe(KeyRingCheckCommandLine.No);
    }

    [Test]
    public void The_switch_counts_as_the_first_argument_only()
    {
        KeyRingCheckCommandLine.IsRequested([KeyRingCheckCommandLine.CheckSwitch]).ShouldBeTrue();
        KeyRingCheckCommandLine.IsRequested([ModeArgument, KeyRingCheckCommandLine.CheckSwitch]).ShouldBeFalse();
        KeyRingCheckCommandLine.IsRequested([]).ShouldBeFalse();
    }

    private static async Task<(int Code, string Output)> CheckAsync(string keyRing, string certificate)
    {
        await using var output = new StringWriter();
        var code = await KeyRingCheckCommandLine.RunAsync(
            [
                KeyRingCheckCommandLine.CheckSwitch,
                ModeArgument,
                $"--{DataProtectionSetup.KeyRingPathKey}={keyRing}",
                $"--{DataProtectionSetup.CertificatePathKey}={certificate}",
            ],
            output);
        return (code, output.ToString().TrimEnd());
    }

    private void WriteKey(string certificate)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Auditus:Deployment:Mode"] = "Internet",
            [DataProtectionSetup.KeyRingPathKey] = _keyRing,
            [DataProtectionSetup.CertificatePathKey] = certificate,
        }).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAuditusDataProtection(configuration);
        using var provider = services.BuildServiceProvider();
        provider.GetRequiredService<IDataProtectionProvider>().CreateProtector(Purpose).Protect(Purpose);
    }

    private void WriteExpiredKey(string certificate)
    {
        WriteKey(certificate);
        var file = KeyFiles().ShouldHaveSingleItem();
        var key = XDocument.Load(file);
        key.Root!.Element(ExpirationDateElement).ShouldNotBeNull().Value =
            DateTime.UtcNow.AddDays(-ExpiredSinceDays).ToString(RoundTripDateFormat, CultureInfo.InvariantCulture);
        key.Save(file);
    }

    private List<string> KeyFileContents() =>
        KeyFiles().Select(file => $"{Path.GetFileName(file)}:{Convert.ToHexString(File.ReadAllBytes(file))}").ToList();

    private List<string> KeyFiles() =>
        Directory.Exists(_keyRing) ? Directory.EnumerateFiles(_keyRing, KeyFilePattern).Order(StringComparer.Ordinal).ToList() : [];
}
