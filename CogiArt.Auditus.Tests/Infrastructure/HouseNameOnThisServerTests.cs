// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Auditus.Api.Infrastructure.Security;
using NSubstitute;
using Shouldly;

namespace CogiArt.Auditus.Tests.Infrastructure;

/// <summary>
/// On a server the service's hosts file leads the name of the app that handles the sign-in to this machine. Only the calls to that app may
/// follow it there: every other fetch keeps refusing the name, and this machine under any other one.
/// </summary>
[TestFixture]
public class HouseNameOnThisServerTests
{
    private const int HttpsPort = 443;

    [TestCase("house.example.org")]
    [TestCase("localhost")]
    public async Task A_fetch_that_is_not_the_one_to_the_house_refuses_a_name_that_leads_to_this_machine(string name)
    {
        var resolver = Substitute.For<IHostAddressResolver>();
        resolver.ResolveAsync(name, Arg.Any<CancellationToken>()).Returns([IPAddress.Loopback]);
        var callback = new PrivateNetworkBlockingConnectCallback(resolver);

        await Should.ThrowAsync<PrivateNetworkAccessBlockedException>(
            async () => await callback.ConnectAsync(name, HttpsPort, CancellationToken.None));
    }
}
