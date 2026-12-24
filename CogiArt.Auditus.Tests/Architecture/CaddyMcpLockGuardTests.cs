// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Auditus.Api.Presentation.Mcp;
using Microsoft.AspNetCore.Http;
using Shouldly;

namespace CogiArt.Auditus.Tests.Architecture;

/// <summary>
/// Caddy's lock on <c>/mcp</c> (deploy/Caddyfile), the second one beside Auditus' own gate: it is read before the allowlist, it judges
/// the address of the connection (never a forwarded header), its path pattern covers every path the gate treats as MCP, and the proxy
/// overwrites <c>X-Forwarded-For</c>. A text check: Caddy itself does not run here.
/// </summary>
[TestFixture]
public class CaddyMcpLockGuardTests
{
    private const string LockImport = "import auditus_mcp";
    private const string AllowlistImport = "import /etc/caddy/auditus-allowlist.caddy";
    private const string NotAPathBlock =
        "\t@not_a_path not vars_regexp {http.request.orig_uri} ^/\n\thandle @not_a_path {\n\t\trespond 404 {\n\t\t\tclose\n\t\t}\n\t}\n";
    private const string DotSegmentsBlock =
        "\t@dot_segments vars_regexp {http.request.orig_uri.path} (?i)(/|%2f)(\\.|%2e){1,2}(/|%2f|$)\n"
        + "\thandle @dot_segments {\n\t\trespond 404 {\n\t\t\tclose\n\t\t}\n\t}\n";
    private const string OutsideBlock =
        "\t@mcp_elsewhere {\n\t\tpath_regexp (?i)^/+mcp/*$\n\t\tnot remote_ip 127.0.0.0/8 ::1/128\n\t}\n"
        + "\thandle @mcp_elsewhere {\n\t\trespond 404 {\n\t\t\tclose\n\t\t}\n\t}\n";
    private const string InsideBlock =
        "\t@mcp_local {\n\t\tpath_regexp (?i)^/+mcp/*$\n\t\tremote_ip 127.0.0.0/8 ::1/128\n\t}\n"
        + "\thandle @mcp_local {\n\t\trewrite * /mcp\n\t\timport auditus_upstream\n\t}\n";
    private const string LockSnippet =
        "(auditus_mcp) {\n" + NotAPathBlock + "\n" + DotSegmentsBlock + "\n" + OutsideBlock + "\n" + InsideBlock + "}\n";
    private const string UpstreamSnippet =
        "(auditus_upstream) {\n\treverse_proxy unix//run/auditus/api.sock {\n\t\theader_up X-Forwarded-For {remote_host}\n"
        + "\t\theader_up -Forwarded\n\t}\n}\n";

    private static string Caddyfile() =>
        File.ReadAllText(Path.Combine(RepositoryPaths.RepositoryRoot(), "deploy", "Caddyfile")).ReplaceLineEndings("\n");

    private static string Directives() =>
        string.Join('\n', Caddyfile().Split('\n').Where(line => !line.TrimStart().StartsWith('#')));

    [Test]
    public void The_lock_stands_before_the_allowlist()
    {
        var text = Directives();

        text.IndexOf(LockImport, StringComparison.Ordinal).ShouldBeGreaterThan(0);
        text.IndexOf(LockImport, StringComparison.Ordinal).ShouldBeLessThan(text.IndexOf(AllowlistImport, StringComparison.Ordinal));
    }

    [TestCase(NotAPathBlock)]
    [TestCase(DotSegmentsBlock)]
    [TestCase(OutsideBlock)]
    [TestCase(InsideBlock)]
    public void Every_matcher_stands_with_its_whole_handle_block(string block)
    {
        Directives().ShouldContain(block, Case.Sensitive);
    }

    [Test]
    public void The_lock_snippet_is_exactly_these_blocks_in_this_order()
    {
        Directives().ShouldContain(LockSnippet, Case.Sensitive);
    }

    [Test]
    public void The_proxy_overwrites_the_forwarded_header_and_no_setting_believes_one()
    {
        var text = Directives();

        text.ShouldContain(UpstreamSnippet, Case.Sensitive);
        text.ShouldNotContain("client_ip");
        text.ShouldNotContain("trusted_proxies");
    }

    [TestCase("x:http://auditus.example.org/mcp")]
    [TestCase("http://auditus.example.org/mcp")]
    [TestCase("mcp")]
    [TestCase("*")]
    public void A_request_target_without_a_leading_slash_is_refused(string target)
    {
        var pattern = Regex.Match(Directives(), @"not vars_regexp \{http\.request\.orig_uri\} (\S+)").Groups[1].Value;

        pattern.ShouldNotBeEmpty();
        Regex.IsMatch(target, pattern).ShouldBeFalse();
        Regex.IsMatch("/mcp", pattern).ShouldBeTrue();
    }

    [TestCase("/x%2Fy/../mcp", true)]
    [TestCase("/mcp//..", true)]
    [TestCase("/api/x%2F..%2F..%2Fmcp", true)]
    [TestCase("/a/%2E%2e/mcp", true)]
    [TestCase("/./mcp", true)]
    [TestCase("/mcp", false)]
    [TestCase("/api/notes/counts", false)]
    [TestCase("/.well-known/x", false)]
    [TestCase("/main.a..b.js", false)]
    public void Dot_segments_are_refused_in_every_writing(string rawPath, bool refused)
    {
        var pattern = Regex.Match(Directives(), @"vars_regexp \{http\.request\.orig_uri\.path\} (\S+)").Groups[1].Value;

        pattern.ShouldNotBeEmpty();
        Regex.IsMatch(rawPath, pattern).ShouldBe(refused);
    }

    [TestCase("/mcp")]
    [TestCase("/MCP")]
    [TestCase("/mcp/")]
    [TestCase("//mcp")]
    [TestCase("///Mcp//")]
    public void The_path_pattern_covers_what_the_gate_treats_as_mcp(string path)
    {
        var patterns = Regex.Matches(Directives(), @"path_regexp (\S+)").Select(match => match.Groups[1].Value).ToList();

        McpRoutes.IsMcpPath(new PathString(path)).ShouldBeTrue();
        patterns.Count.ShouldBe(2);
        patterns.ShouldAllBe(pattern => Regex.IsMatch(path, pattern));
    }
}
