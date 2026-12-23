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
    private const string OutsideLock = "not remote_ip 127.0.0.0/8 ::1/128";
    private const string InsideLock = "remote_ip 127.0.0.0/8 ::1/128";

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

    [Test]
    public void The_lock_judges_the_connection_address_and_the_proxy_overwrites_the_forwarded_header()
    {
        var text = Directives();

        text.ShouldContain(OutsideLock);
        text.ShouldContain(InsideLock);
        text.ShouldContain("header_up X-Forwarded-For {remote_host}");
        text.ShouldNotContain("client_ip");
        text.ShouldNotContain("trusted_proxies");
    }

    [Test]
    public void The_loopback_way_forwards_only_the_literal_path()
    {
        Directives().ShouldContain("rewrite * /mcp\n\t\timport auditus_upstream");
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
