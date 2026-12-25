// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Presentation.Hosting;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.Core;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The pairing commands of this app: an installation in a local network is not paired with another app, because its pages are served
/// over plain http and it maps no route of the shared sign-in.
/// </summary>
[TestFixture]
public class AuditusPairingCommandLineTests
{
    [TestCase(KcPairingCommandLine.OfferSwitch)]
    [TestCase(KcPairingCommandLine.LinkSwitch)]
    public async Task An_installation_in_a_local_network_is_not_paired(string pairingSwitch)
    {
        var services = new ServiceCollection();
        services.Configure<CogiArtCommonOptions>(options => options.Hosting.AllowLanAccess = true);
        await using var provider = services.BuildServiceProvider();
        using var error = new StringWriter();

        var exitCode = await AuditusPairingCommandLine.RunAsync(
            provider, [pairingSwitch], new StringReader("code"), TextWriter.Null, error);

        exitCode.ShouldBe(KcPairingCommandLine.NoSuchSideExitCode);
        error.ToString().ShouldContain("local network");
    }
}
