// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Auditus.Api.Application.Services;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The gate's second check of a request from the same server: only a loopback client address. That it came over the proxy socket is the
/// library's check in front of the gate (<c>McpSameMachineApiTests</c>).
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
    public void Only_a_loopback_address_is_admitted(string address, bool admitted)
    {
        McpSameMachineRule.Admits(IPAddress.Parse(address)).ShouldBe(admitted);
    }

    [Test]
    public void A_request_without_an_address_is_refused()
    {
        McpSameMachineRule.Admits(client: null).ShouldBeFalse();
    }
}
