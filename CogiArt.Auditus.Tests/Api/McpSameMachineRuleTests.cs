// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Auditus.Api.Application.Services;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// Which request counts as coming from the same server: only one over the proxy socket whose reported address is loopback.
/// </summary>
[TestFixture]
public class McpSameMachineRuleTests
{
    [TestCase("127.0.0.1", true)]
    [TestCase("127.255.0.9", true)]
    [TestCase("::1", true)]
    [TestCase("::ffff:127.0.0.1", true)]
    [TestCase("::ffff:192.168.1.5", false)]
    [TestCase("192.168.1.5", false)]
    [TestCase("172.30.0.2", false)]
    [TestCase("203.0.113.9", false)]
    [TestCase("0.0.0.0", false)]
    [TestCase("::", false)]
    [TestCase("fe80::1", false)]
    public void Only_loopback_over_the_proxy_socket_is_admitted(string address, bool admitted)
    {
        McpSameMachineRule.Admits(arrivedOverProxySocket: true, IPAddress.Parse(address)).ShouldBe(admitted);
        McpSameMachineRule.Admits(arrivedOverProxySocket: false, IPAddress.Parse(address)).ShouldBeFalse();
    }

    [Test]
    public void A_request_without_an_address_is_refused()
    {
        McpSameMachineRule.Admits(arrivedOverProxySocket: true, client: null).ShouldBeFalse();
    }
}
