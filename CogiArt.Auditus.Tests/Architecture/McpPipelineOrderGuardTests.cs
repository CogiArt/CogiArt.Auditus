// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace CogiArt.Auditus.Tests.Architecture;

/// <summary>
/// Keeps the MCP part of the request pipeline in <c>Program.cs</c> in its order, each call exactly once: the forwarded headers and HSTS
/// of the internet mode first (so the scheme and the client address are known before any check and refusals carry HSTS), the
/// forwarding of the local host name <c>localhost</c> to the one local address (before every check, the UI files and the sign-in, so
/// such a request gets nothing but the redirect), the request guard (cross-site,
/// origin, custom header), Auditus' MCP gate (foreign origin 403, switch and configuration 404) before the UI files, so a GET on
/// <c>/mcp</c> never gets the UI, and before the sign-in, so a scanner learns nothing while MCP is off; then sign-in, authorization and
/// the endpoints of CogiArt.Common, which map the library's MCP route (<c>MapAuditusMcp</c>, exactly once, from
/// <c>CogiArtCommonSetup</c>). A source scan like Klacks' MCP pipeline guard, proven by bad samples.
/// </summary>
[TestFixture]
public class McpPipelineOrderGuardTests
{
    private const string ProgramFile = "Program.cs";
    private const int CanonicalHostIndex = 2;
    private const int RequestGuardIndex = 3;
    private const int GateIndex = 4;

    private static readonly string[] OrderedCalls =
    [
        "app.UseAuditusForwardedHeaders();",
        "app.UseAuditusHsts();",
        "app.UseMiddleware<CanonicalLocalHostMiddleware>();",
        "app.UseMiddleware<RequestGuardMiddleware>();",
        "app.UseMiddleware<McpGateMiddleware>();",
        "app.UseAuditusUiFiles(",
        "app.UseAuthentication();",
        "app.UseAuthorization();",
        "app.UseRateLimiter();",
        "app.MapAuditusCogiArtCommon();",
    ];

    private const string CommonSetupFile = "CogiArtCommonSetup.cs";
    private const string MapMcpCall = "endpoints.MapAuditusMcp();";
    private const string MapMcpName = "MapAuditusMcp(";

    [Test]
    public void Program_runs_guard_gate_ui_files_sign_in_authorization_and_the_endpoint_in_this_order()
    {
        var source = File.ReadAllText(Path.Combine(RepositoryPaths.ApiRoot(), ProgramFile));

        Violations(source).ShouldBeEmpty();
    }

    [Test]
    public void The_mcp_route_is_mapped_exactly_once_with_the_endpoints_of_cogiart_common_and_nowhere_in_program()
    {
        var program = File.ReadAllText(Path.Combine(RepositoryPaths.ApiRoot(), ProgramFile));
        var setup = File.ReadAllText(Path.Combine(RepositoryPaths.ApiRoot(), "Presentation", "Hosting", CommonSetupFile));

        program.ShouldNotContain(MapMcpName);
        setup.Split(MapMcpCall).Length.ShouldBe(2);
        RepositoryPaths.ApiSourceFiles()
            .Where(path => File.ReadAllText(path).Contains("." + MapMcpName, StringComparison.Ordinal))
            .Select(Path.GetFileName).ShouldBe([CommonSetupFile]);
    }

    [Test]
    public void The_guard_detects_the_gate_after_the_ui_files()
    {
        Violations(string.Join('\n', Swapped(GateIndex, GateIndex + 1))).ShouldNotBeEmpty();
    }

    [Test]
    public void The_guard_detects_the_forwarded_headers_after_the_request_guard()
    {
        Violations(string.Join('\n', Swapped(0, RequestGuardIndex))).ShouldNotBeEmpty();
    }

    [Test]
    public void The_guard_detects_the_canonical_host_forwarding_after_the_ui_files()
    {
        Violations(string.Join('\n', Swapped(CanonicalHostIndex, GateIndex + 1))).ShouldNotBeEmpty();
    }

    [Test]
    public void The_guard_detects_a_missing_or_doubled_call()
    {
        Violations(string.Join('\n', OrderedCalls.Where(call => call != OrderedCalls[GateIndex]))).ShouldNotBeEmpty();
        Violations(string.Join('\n', OrderedCalls.Append(OrderedCalls[GateIndex]))).ShouldNotBeEmpty();
    }

    private static string[] Swapped(int first, int second)
    {
        var calls = OrderedCalls.ToArray();
        (calls[first], calls[second]) = (calls[second], calls[first]);
        return calls;
    }

    private static List<string> Violations(string source)
    {
        var violations = new List<string>();
        var previous = -1;
        foreach (var call in OrderedCalls)
        {
            var first = source.IndexOf(call, StringComparison.Ordinal);
            if (first < 0)
            {
                violations.Add($"missing: {call}");
                continue;
            }

            if (source.IndexOf(call, first + call.Length, StringComparison.Ordinal) >= 0)
            {
                violations.Add($"more than once: {call}");
            }

            if (first < previous)
            {
                violations.Add($"out of order: {call}");
            }

            previous = first;
        }

        return violations;
    }
}
