// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.Versioning;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Tests.Integration;
using CogiArt.Common.Api.Hosting;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The unix socket of the native server where file modes exist (the Linux workflow): the socket gets the mode 0660, a socket folder
/// open to other users or writable by its group stops the start, and so does a key ring the configured certificate cannot open.
/// </summary>
[TestFixture]
[NonParallelizable]
[Platform("Linux")]
[SupportedOSPlatform("linux")]
[Category(LinuxServerCategory.Name)]
public class LinuxServerSocketTests
{
    private const UnixFileMode OpenToOthers = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
        | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute;

    private const UnixFileMode GroupWritable = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
        | UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.GroupExecute;

    private string _folder = null!;
    private string _codeFile = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _folder = Path.Combine(Path.GetTempPath(), $"auditus-linux-{Guid.NewGuid():N}");
        _codeFile = Path.Combine(_folder, SetupCodeRules.FileName);
    }

    [TearDown]
    public async Task TearDown()
    {
        await TestDatabase.RemoveOwnerAsync();
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Test]
    public void The_socket_gets_the_mode_for_the_proxy_group()
    {
        var socket = UnixSocketHttp.SocketPathIn(_folder);

        using var factory = AuditusApiFactory.StartOnUnixSocket(socket, InternetModeApiTests.InternetSettings(_codeFile, null));

        File.GetUnixFileMode(socket).ShouldBe(DeploymentDefaults.UnixSocketFileMode);
    }

    [TestCase(OpenToOthers, KcUnixSocketCheck.SocketFolderOpenProblemFormat)]
    [TestCase(GroupWritable, KcUnixSocketCheck.SocketFolderGroupWritableProblemFormat)]
    public void A_socket_folder_with_too_much_access_stops_the_start(UnixFileMode mode, string problemFormat)
    {
        var socket = UnixSocketHttp.SocketPathIn(_folder);
        File.SetUnixFileMode(_folder, mode);
        var settings = InternetModeApiTests.InternetSettings(_codeFile, null);

        var failure = Should.Throw<Exception>(() => AuditusApiFactory.StartOnUnixSocket(socket, settings));

        failure.ToString().ShouldContain(string.Format(System.Globalization.CultureInfo.InvariantCulture, problemFormat, socket));
    }

    [Test]
    public void A_key_ring_of_another_certificate_stops_the_start()
    {
        var keyRing = Path.Combine(_folder, "keyring");
        var socket = UnixSocketHttp.SocketPathIn(Path.Combine(_folder, "first"));
        using (AuditusApiFactory.StartOnUnixSocket(socket, InternetModeApiTests.InternetSettings(_codeFile, null), keyRingPath: keyRing))
        {
        }

        var otherCertificate = InternetModeApiTests.InternetSettings(_codeFile, null);
        var secondSocket = UnixSocketHttp.SocketPathIn(Path.Combine(_folder, "second"));

        var failure = Should.Throw<Exception>(() =>
            AuditusApiFactory.StartOnUnixSocket(secondSocket, otherCertificate, keyRingPath: keyRing));

        failure.ToString().ShouldContain(KcKeyRingCheck.RoundTripProblem);
    }
}
