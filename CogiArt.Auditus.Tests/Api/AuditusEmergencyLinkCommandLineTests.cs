// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Presentation.Hosting;
using CogiArt.Common.Api.Auth.Maintenance;
using CogiArt.Common.Api.Core;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The emergency link command of this app: only its own switch is taken, and an installation in a local network creates no link, because
/// it maps no route that would take it.
/// </summary>
[TestFixture]
public class AuditusEmergencyLinkCommandLineTests
{
    [TestCase(KcOwnerCommandLine.EmergencyLinkSwitch, true)]
    [TestCase(KcOwnerCommandLine.ResetSwitch, false)]
    [TestCase(KcOwnerCommandLine.WayBackSwitch, false)]
    public void Only_the_emergency_link_switch_is_taken(string commandSwitch, bool taken) =>
        AuditusEmergencyLinkCommandLine.IsRequested([commandSwitch]).ShouldBe(taken);

    [Test]
    public async Task An_installation_in_a_local_network_creates_no_link()
    {
        var services = new ServiceCollection();
        services.Configure<CogiArtCommonOptions>(options => options.Hosting.AllowLanAccess = true);
        await using var provider = services.BuildServiceProvider();
        using var error = new StringWriter();

        var exitCode = await AuditusEmergencyLinkCommandLine.RunAsync(
            provider, [KcOwnerCommandLine.EmergencyLinkSwitch], TextWriter.Null, error);

        exitCode.ShouldBe(KcOwnerCommandLine.NoSuchSideExitCode);
        error.ToString().ShouldContain("local network");
    }
}
