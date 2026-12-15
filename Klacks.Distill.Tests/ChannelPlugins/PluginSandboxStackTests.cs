// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.ChannelPlugins;
using Klacks.Distill.Api.Infrastructure.ChannelPlugins;
using Shouldly;

namespace Klacks.Distill.Tests.ChannelPlugins;

/// <summary>
/// Hostile scripts that would exhaust the native stack or allocate in one native call outside Jint's limits must end the run, never
/// the process: a deep structure turned into a string, flattened or serialised, a deep source expression, huge single allocations.
/// </summary>
[TestFixture]
public class PluginSandboxStackTests
{
    private const string Deep = "let a = []; for (let i = 0; i < 100000; i++) { a = [a]; } ";

    private StandalonePluginHttpClientFactory _clients = null!;

    [SetUp]
    public void SetUp() => _clients = new StandalonePluginHttpClientFactory(new PluginReplayHandler(_ => PluginReplayHandler.Json("{}")));

    [TearDown]
    public void TearDown() => _clients.Dispose();

    private async Task<PluginRunOutcome> CheckAsync(string body) =>
        (await PluginSandboxFixture.Runner(_clients).CheckAsync(PluginSandboxFixture.Input(PluginSandboxFixture.Module(body)), CancellationToken.None)).Outcome;

    [TestCase(Deep + "return { userId: String(JSON.stringify(a).length) };")]
    [TestCase(Deep + "return { userId: String(String(a).length) };")]
    [TestCase(Deep + "return { userId: String(a.flat(Infinity).length) };")]
    [TestCase(Deep + "return { userId: String(a.toString().length) };")]
    [TestCase("let o = {}; for (let i = 0; i < 100000; i++) { o = { o: o }; } return { userId: String(JSON.stringify(o).length) };")]
    [TestCase("let f = function () { return 1; }; for (let i = 0; i < 100000; i++) { f = f.bind(null); } return { userId: String(f()) };")]
    [TestCase(Deep + "return a;")]
    public async Task A_deep_structure_ends_the_run_and_not_the_process(string body)
    {
        (await CheckAsync(body)).ShouldNotBe(PluginRunOutcome.Ok);
    }

    [Test]
    public async Task A_deep_prototype_chain_is_walked_without_a_crash()
    {
        (await CheckAsync("let o = {}; for (let i = 0; i < 100000; i++) { o = Object.create(o); } return { userId: String(o.missing) };"))
            .ShouldBe(PluginRunOutcome.Ok);
    }

    [Test]
    public async Task A_deep_source_expression_ends_the_run()
    {
        (await CheckAsync("return " + new string('(', 50_000) + "1" + new string(')', 50_000) + ";")).ShouldBe(PluginRunOutcome.Failed);
    }

    [TestCase("return { userId: String('x'.repeat(2 ** 28).length) };")]
    [TestCase("return { userId: String(''.padEnd(2 ** 28, 'ab').length) };")]
    [TestCase("return { userId: String(new ArrayBuffer(2 ** 28).byteLength) };")]
    [TestCase("return { userId: String(new Uint8Array(2 ** 28).length) };")]
    [TestCase("return { userId: String(Array(1e7).join('xxxxxxxx').length) };")]
    [TestCase("const s = 'x'.repeat(1 << 20); return { userId: String(Array(100000).fill(s).join('').length) };")]
    [TestCase("let s = 'x'; for (;;) { s = s + s; }")]
    public async Task A_huge_single_allocation_ends_the_run(string body)
    {
        (await CheckAsync(body)).ShouldBe(PluginRunOutcome.Failed);
    }
}
