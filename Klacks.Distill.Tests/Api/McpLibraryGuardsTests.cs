// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Mcp.Guards;
using Klacks.Distill.Tests.Integration;
using Microsoft.AspNetCore.Authentication.Cookies;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The library's guard helpers on the real application: the MCP route is mapped and needs the MCP policy, no other endpoint names the
/// MCP policy or scheme and every owner route below <c>api/mcp/</c> is pinned to the owner's cookie scheme alone
/// (<see cref="McpGuards.EndpointViolations"/>); Distill's tools (one per read skill) keep the library's tool rules and scopes
/// (<see cref="McpGuards.ToolViolations"/>); the application's logging configuration keeps the library's filters that hide the SDK's
/// method lines and the per-request lines of the token sign-in (<see cref="McpGuards.LogFilterViolations"/>).
/// </summary>
[TestFixture]
public class McpLibraryGuardsTests
{
    private DistillApiFactory _factory = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = new DistillApiFactory();
        _ = _factory.Server;
    }

    [OneTimeTearDown]
    public void OneTimeTearDown() => _factory.Dispose();

    [Test]
    public void The_endpoints_have_no_violation() =>
        McpGuards.EndpointViolations(_factory.Services, CookieAuthenticationDefaults.AuthenticationScheme).ShouldBeEmpty();

    [Test]
    public void The_tools_have_no_violation() => McpGuards.ToolViolations(_factory.Services).ShouldBeEmpty();

    [Test]
    public void The_log_filters_have_no_violation() => McpGuards.LogFilterViolations(_factory.Services).ShouldBeEmpty();
}
