// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.ChannelPlugins;
using CogiArt.Auditus.Api.Infrastructure.ChannelPlugins;
using Shouldly;

namespace CogiArt.Auditus.Tests.ChannelPlugins;

/// <summary>
/// Hostile scripts that would exhaust the native stack or allocate in one native call outside Jint's limits must end the run, never
/// the process: a deep structure turned into a string, flattened or serialised (also on a 1 MiB stack), a deep source expression, huge
/// single allocations and the amplifying built-ins (stringify, replace, split, raw, concat). The bounded built-ins keep the native
/// results, a large answer is not script memory, memory kept across calls still is.
/// </summary>
[TestFixture]
public class PluginSandboxStackTests
{
    private const string Deep = "let a = []; for (let i = 0; i < 100000; i++) { a = [a]; } ";
    private const long MiB = 1024 * 1024;
    private const long MaxAllocatedMiB = 128;

    private static readonly ChannelPluginRunOptions ProductionClock =
        PluginSandboxFixture.FastOptions with { ScriptTime = ChannelPluginRunOptions.Default.ScriptTime };

    private StandalonePluginHttpClientFactory _clients = null!;

    [SetUp]
    public void SetUp() => _clients = new StandalonePluginHttpClientFactory(new PluginReplayHandler(_ => PluginReplayHandler.Json("{}")));

    [TearDown]
    public void TearDown() => _clients.Dispose();

    private async Task<PluginRunOutcome> CheckAsync(string body, ChannelPluginRunOptions? options = null) =>
        (await PluginSandboxFixture.Runner(_clients, options).CheckAsync(PluginSandboxFixture.Input(PluginSandboxFixture.Module(body)), CancellationToken.None)).Outcome;

    private async Task<(PluginRunOutcome Outcome, long AllocatedMiB)> MeasuredCheckAsync(string body)
    {
        var before = GC.GetTotalAllocatedBytes(true);
        var outcome = await CheckAsync(body, ProductionClock);
        return (outcome, (GC.GetTotalAllocatedBytes(true) - before) / MiB);
    }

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

    [TestCase(Deep + "return { userId: String(JSON.stringify(a).length) };")]
    [TestCase("let o = {}; for (let i = 0; i < 100000; i++) { o = { o: o }; } return { userId: String(JSON.stringify(o).length) };")]
    [TestCase("let f = function () { return 1; }; for (let i = 0; i < 100000; i++) { f = f.bind(null); } return { userId: String(f()) };")]
    [TestCase(Deep + "return { userId: String(a.toLocaleString().length) };")]
    public async Task A_deep_structure_ends_the_run_also_on_a_small_stack(string body)
    {
        (await CheckAsync(body, PluginSandboxFixture.FastOptions with { StackBytes = (int)MiB })).ShouldNotBe(PluginRunOutcome.Ok);
    }

    [Test]
    public async Task A_deep_prototype_chain_is_walked_without_a_crash()
    {
        (await CheckAsync("let o = {}; for (let i = 0; i < 100000; i++) { o = Object.create(o); } return { userId: String(o.missing) };", ProductionClock))
            .ShouldBe(PluginRunOutcome.Ok);
    }

    [TestCase("return { userId: String('x'.repeat(2 ** 28).length) };")]
    [TestCase("return { userId: String(''.padEnd(2 ** 28, 'ab').length) };")]
    [TestCase("return { userId: String(new ArrayBuffer(2 ** 28).byteLength) };")]
    [TestCase("return { userId: String(new Uint8Array(2 ** 28).length) };")]
    [TestCase("return { userId: String(Array(1e7).join('xxxxxxxx').length) };")]
    [TestCase("const s = 'x'.repeat(1 << 20); return { userId: String(Array(100000).fill(s).join('').length) };")]
    [TestCase("let s = 'x'; for (;;) { s = s + s; }")]
    [TestCase("const s = 'x'.repeat(4000000); const t = s+s+s+s+s+s+s+s+s+s+s+s+s+s+s+s+s+s+s+s; return { userId: String(t.indexOf('y')) };")]
    [TestCase("let t = 'x'.repeat(4000000); for (let i = 0; i < 6; i++) { t = t + t; } return { userId: String(t.indexOf('y')) };")]
    [TestCase("let s = 'x'.repeat(4000000); s = s + s; s = s + s; return { userId: String(Object.keys(s).length) };")]
    [TestCase("const s = 'x'.repeat(4000000); const r = Object.keys(s); return { userId: String(r.length) };")]
    [TestCase("const s = 'x'.repeat(4000000); const r = Object.values(s); return { userId: String(r.length) };")]
    [TestCase("const s = 'x'.repeat(4000000); const r = Object.entries(s); return { userId: String(r.length) };")]
    [TestCase("const s = 'x'.repeat(4000000); const r = Object.getOwnPropertyNames(s); return { userId: String(r.length) };")]
    [TestCase("const s = 'x'.repeat(4000000); const r = Object.getOwnPropertyDescriptors(s); return { userId: String(r.length) };")]
    [TestCase("const s = 'x'.repeat(4000000); const r = Object.assign({}, s); return { userId: String(r.length) };")]
    [TestCase("const s = 'x'.repeat(4000000); const r = Reflect.ownKeys(s); return { userId: String(r.length) };")]
    [TestCase("const s = 'x'.repeat(4000000); const r = Array.from(s); return { userId: String(r.length) };")]
    [TestCase("const s = 'x'.repeat(4000000); const r = [...s]; return { userId: String(r.length) };")]
    [TestCase("const s = 'x'.repeat(4000000); const r = Array.prototype.slice.call(s); return { userId: String(r.length) };")]
    [TestCase("const s = 'x'.repeat(4000000); const r = Array.prototype.map.call(s, c => c); return { userId: String(r.length) };")]
    [TestCase("const s = 'x'.repeat(4000000); const r = Array.prototype.toReversed.call(s); return { userId: String(r.length) };")]
    [TestCase("const s = 'x'.repeat(4000000); const r = Array.prototype.toSorted.call(s); return { userId: String(r.length) };")]
    [TestCase("const s = 'x'.repeat(4000000); const r = Object.keys(new String(s)); return { userId: String(r.length) };")]
    [TestCase("const s = 'x'.repeat(4000000); const r = Array.from({ length: 4000000 }, () => 1); return { userId: String(r.length) };")]
    [TestCase("const s = 'x'.repeat(4000000); const r = Object.entries(Object.assign({}, Array(100000).fill(s))); return { userId: String(r.length) };")]
    [TestCase("let a = ['xxxxxxxx']; for (let i = 0; i < 22; i++) { a = [a, a]; } return { userId: String(JSON.stringify(a).length) };")]
    [TestCase("const a = Array(90000).fill(1); return { userId: String(JSON.stringify(a, null, 10).length) };")]
    [TestCase("let s = 'x'.repeat(12000); return { userId: String(s.replaceAll('x', s).length) };")]
    [TestCase("let s = 'x'.repeat(12000); return { userId: String(s.replace(/x/g, () => s).length) };")]
    [TestCase("let s = 'x'.repeat(30000); return { userId: String(s.replace(/x/g, \"$'\").length) };")]
    [TestCase("let s = 'x'.repeat(12000); return { userId: String(/x/g[Symbol.replace](s, s).length) };")]
    [TestCase("return { userId: String('x'.repeat(4000000).split('').length) };")]
    [TestCase("const s = 'x'.repeat(4000000); return { userId: String(String.raw({ raw: Array(50).fill(s) }).length) };")]
    [TestCase("const s = 'x'.repeat(4000000); return { userId: String(s.concat(s, s, s, s, s, s, s, s, s).length) };")]
    [TestCase("const a = Array(100000).fill(1); return { userId: String(a.concat(a, a, a, a, a, a, a, a, a, a, a, a, a, a, a).length) };")]
    public async Task A_huge_single_allocation_ends_the_run(string body)
    {
        var (outcome, allocatedMiB) = await MeasuredCheckAsync(body);

        outcome.ShouldNotBe(PluginRunOutcome.Ok);
        allocatedMiB.ShouldBeLessThan(MaxAllocatedMiB);
    }

    [TestCase("x", "return { userId: String(Array(50).fill(s).toLocaleString().length) };")]
    [TestCase("x", "return { userId: String([Array(50).fill(s)].toLocaleString().length) };")]
    [TestCase("x", "return { userId: String(String(Array(50).fill(s)).length) };")]
    [TestCase("x", "return { userId: String(s.match(/./g).length) };")]
    [TestCase("x", "return { userId: String(Array.from(s.matchAll(/./g)).length) };")]
    [TestCase("\\u20AC", "return { userId: String(encodeURIComponent(encodeURIComponent(s)).length) };")]
    [TestCase("\\u20AC", "return { userId: String(encodeURI(s).length) };")]
    [TestCase("\\u20AC", "return { userId: String(escape(s).length) };")]
    [TestCase("\\uFDFA", "return { userId: String(s.normalize('NFKD').length) };")]
    [TestCase("\\u0149", "return { userId: String(s.toUpperCase().length) };")]
    [TestCase("\\u0149", "return { userId: String(s.toLocaleUpperCase().length) };")]
    public async Task An_amplifier_on_a_long_built_string_ends_the_run(string unit, string attack)
    {
        var (outcome, allocatedMiB) = await MeasuredCheckAsync(
            "let s = '" + unit + "'.repeat(250000); for (let i = 0; i < 4; i++) { s = s + s; } " + attack);

        outcome.ShouldNotBe(PluginRunOutcome.Ok);
        allocatedMiB.ShouldBeLessThan(MaxAllocatedMiB);
    }

    [Test]
    public async Task The_input_bounded_built_ins_keep_the_native_results()
    {
        var result = await PluginSandboxFixture.Runner(_clients).ReadAsync(
            PluginSandboxFixture.Input(PluginSandboxFixture.Module("return null;", """
                const text = [1, 'a', null].toLocaleString() + 'aXb'.toLowerCase() + 'aXb'.toUpperCase() + 'a1b2'.match(/\d/g).join('')
                  + Array.from('a1b2'.matchAll(/\d/g), m => m[0]).join('') + /b/[Symbol.match]('abc')[0] + encodeURIComponent('ä b')
                  + encodeURI('a b') + escape('ä') + '\u0041\u030A'.normalize('NFC').length;
                return { messages: [{ id: '1', kind: 'mention', text: text, createdUtc: '2026-12-15T10:00:00Z' }] };
                """)),
            null, PluginSandboxFixture.Now.AddDays(-1), 1, CancellationToken.None);

        result.Messages.ShouldHaveSingleItem().Notification.Text.ShouldBe("1,a,axbAXB1212b%C3%A4%20ba%20b%E41");
    }

    [Test]
    public async Task The_bounded_replace_split_and_stringify_keep_the_native_results()
    {
        var result = await PluginSandboxFixture.Runner(_clients).ReadAsync(
            PluginSandboxFixture.Input(PluginSandboxFixture.Module("return null;", """
                const text = 'abc-abc'.replace(/(?<n>b)/g, "[$<n>|$1|$&|$`|$'|$$|$9]") + 'x.y'.replaceAll('.', () => '!') + 'a,b'.split(',').length
                  + JSON.stringify({ v: 1, o: [[1, 2, 'a\n']], s: 'x' }, ['v', 'o']) + JSON.stringify([1, { a: 2 }], null, 1)
                  + String.raw({ raw: ['a', 'b'] }, 1) + 'a'.concat('b', 1);
                return { messages: [{ id: '1', kind: 'mention', text: text, createdUtc: '2026-12-15T10:00:00Z' }] };
                """)),
            null, PluginSandboxFixture.Now.AddDays(-1), 1, CancellationToken.None);

        result.Messages.ShouldHaveSingleItem().Notification.Text.ShouldBe(
            "a[b|b|b|a|c-abc|$|$9]c-a[b|b|b|abc-a|c|$|$9]cx!y2{\"v\":1,\"o\":[[1,2,\"a\\n\"]]}[\n 1,\n {\n  \"a\": 2\n }\n]a1bab1");
    }

    [Test]
    public async Task Memory_kept_across_calls_still_counts()
    {
        (await CheckAsync(
                "const keep = []; for (let i = 0; i < 6; i++) { for (let j = 0; j < 10; j++) { keep.push('y'.repeat(2000000) + i + j); } ctx.call('item', { path: { id: String(i) } }); } return { userId: 'u' + keep.length };",
                ChannelPluginRunOptions.Default))
            .ShouldBe(PluginRunOutcome.Failed);
    }

    [Test]
    public async Task Twenty_answers_within_the_run_budget_do_not_count_against_the_script_memory()
    {
        UseAnswer("{\"items\":[" + string.Join(",", Enumerable.Range(0, 2000).Select(i => "{\"id\":" + i + ",\"text\":\"" + new string('a', 80) + "\"}")) + "]}");

        var outcome = await CheckAsync(
            "let n = 0; for (let i = 0; i < 20; i++) { n += ctx.call('item', { path: { id: String(i) } }).json.items.length; } return { userId: 'u' + n };",
            ChannelPluginRunOptions.Default);

        outcome.ShouldBe(PluginRunOutcome.Ok);
    }

    [Test]
    public async Task Answers_over_four_MiB_in_one_run_end_it_as_unavailable()
    {
        UseAnswer("{\"text\":\"" + new string('a', 900 * 1024) + "\"}");

        var outcome = await CheckAsync(
            "for (let i = 0; i < 5; i++) { ctx.call('item', { path: { id: String(i) } }); } return { userId: 'u' };", ChannelPluginRunOptions.Default);

        outcome.ShouldBe(PluginRunOutcome.Unavailable);
    }

    [Test]
    public async Task Too_many_json_values_end_the_run_as_unavailable_and_keep_the_peak_low()
    {
        UseAnswer("[" + string.Join(",", Enumerable.Repeat("[]", 280_000)) + "]");
        var before = GC.GetTotalAllocatedBytes(true);

        var outcome = await CheckAsync(
            "const keep = []; for (let i = 0; i < 20; i++) { keep.push(ctx.call('item', { path: { id: '1' } }).json); } return { userId: 'u' + keep.length };",
            ChannelPluginRunOptions.Default);

        outcome.ShouldBe(PluginRunOutcome.Unavailable);
        ((GC.GetTotalAllocatedBytes(true) - before) / MiB).ShouldBeLessThan(MaxAllocatedMiB);
    }

    private void UseAnswer(string answer)
    {
        _clients.Dispose();
        _clients = new StandalonePluginHttpClientFactory(new PluginReplayHandler(_ => PluginReplayHandler.Json(answer)));
    }

    [Test]
    public async Task A_module_that_awaits_forever_ends_within_the_script_time()
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();

        var result = await PluginSandboxFixture.Runner(_clients).CheckAsync(
            PluginSandboxFixture.Input("await new Promise(() => {});\n" + PluginSandboxFixture.Module("return { userId: 'u' };")), CancellationToken.None);

        result.Outcome.ShouldNotBe(PluginRunOutcome.Ok);
        watch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(3));
    }
}
