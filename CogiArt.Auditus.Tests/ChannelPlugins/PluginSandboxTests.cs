// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Net;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.ChannelPlugins;
using Shouldly;
using static CogiArt.Auditus.Tests.ChannelPlugins.PluginSandboxFixture;

namespace CogiArt.Auditus.Tests.ChannelPlugins;

/// <summary>
/// The sandbox and the facade: the script contract of design section 3 and the hostile scripts of the P1 brief. A run ended by the host
/// cannot be caught or continued by the script, network waits are not script time, and no secret reaches the script.
/// </summary>
[TestFixture]
public class PluginSandboxTests
{
    private const string Item = """{"id":8863}""";

    private PluginReplayHandler _transport = null!;
    private StandalonePluginHttpClientFactory _clients = null!;
    private Func<HttpRequestMessage, HttpResponseMessage> _answer = null!;

    [SetUp]
    public void SetUp()
    {
        _answer = _ => PluginReplayHandler.Json(Item);
        _transport = new PluginReplayHandler(request => _answer(request));
        _clients = new StandalonePluginHttpClientFactory(_transport);
    }

    [TearDown]
    public void TearDown()
    {
        _clients.Dispose();
        _transport.Dispose();
    }

    private Task<PluginCheckResult> CheckAsync(string body, ChannelPluginRunOptions? options = null) =>
        Runner(_clients, options).CheckAsync(Input(Module(body)), CancellationToken.None);

    private Task<PluginReadResult> ReadAsync(string body, string? state = null) =>
        Runner(_clients).ReadAsync(Input(Module("return null;", body)), state, Now.AddDays(-1), ChannelPluginLimits.MaxMessages, CancellationToken.None);

    [Test]
    public async Task Check_answers_the_identity_and_null_means_sign_in_required()
    {
        var ok = await CheckAsync("return { userId: 'u-42', userName: ' Owner\\u202e ' };");
        var refused = await CheckAsync("return null;");
        var malformed = await CheckAsync("return { userId: 'a/b' };");

        ok.Outcome.ShouldBe(PluginRunOutcome.Ok);
        ok.Account.ShouldBe(new PluginAccountIdentity("u-42", "Owner"));
        refused.Outcome.ShouldBe(PluginRunOutcome.SignInRequired);
        malformed.Outcome.ShouldBe(PluginRunOutcome.Failed);
    }

    [Test]
    public async Task The_context_carries_settings_state_times_and_no_secret()
    {
        var result = await ReadAsync("""
            const seen = JSON.stringify(ctx) + JSON.stringify(Object.keys(ctx.settings));
            return { messages: [], state: seen + '|' + ctx.state + '|' + ctx.sinceUtc + '|' + ctx.nowUtc + '|' + ctx.maxMessages + '|' + ctx.account.userId };
            """, "prev");

        result.Outcome.ShouldBe(PluginRunOutcome.Ok);
        result.State!.ShouldNotContain(Secret);
        result.State.ShouldNotContain("token");
        result.State.ShouldContain("\"server\":\"social.example\"");
        result.State.ShouldEndWith("|prev|2026-12-14T12:00:00Z|2026-12-15T12:00:00Z|100|u1");
    }

    [Test]
    public async Task Read_cleans_messages_and_drops_malformed_future_old_and_duplicate_ones()
    {
        var result = await ReadAsync("""
            return { state: 's2', complete: false, messages: [
              { id: '1', conversation: 'c', kind: 'reply', senderName: 'Ann\u0000', senderAddress: 'ann@x', text: 'Hi\u0007 there', createdUtc: '2026-12-15T10:00:00Z', isBot: false },
              { id: '1', conversation: 'c', kind: 'reply', createdUtc: '2026-12-15T10:00:00Z' },
              { id: '2', kind: 'like', createdUtc: '2026-12-15T10:00:00Z' },
              { id: '3', kind: 'mention', createdUtc: '2026-12-15T10:00:00+01:00' },
              { id: '4', kind: 'mention', createdUtc: '2030-01-01T00:00:00Z' },
              { id: '5', kind: 'mention', createdUtc: '2026-12-01T00:00:00Z' },
              { id: '../6', kind: 'mention', createdUtc: '2026-12-15T10:00:00Z' },
              { id: '7', kind: 'direct', text: 42, createdUtc: '2026-12-15T10:00:00Z' },
              { id: '8', kind: 'direct', createdUtc: '2026-12-15T11:00:00.123Z', isBot: true }
            ] };
            """);

        result.Outcome.ShouldBe(PluginRunOutcome.Ok);
        result.State.ShouldBe("s2");
        result.Complete.ShouldBeFalse();
        result.Dropped.ShouldBe(7);
        result.Messages.Select(message => message.Key).ShouldBe(["c|1", "8"]);
        var first = result.Messages[0].Notification;
        first.Id.ShouldBe("c|1");
        first.ItemId.ShouldBe("1");
        first.Kind.ShouldBe(NetworkNotificationKind.Reply);
        first.SenderName.ShouldBe("Ann");
        first.Text.ShouldBe("Hi there");
        first.CreatedUtc.ShouldBe(new DateTime(2026, 12, 15, 10, 0, 0, DateTimeKind.Utc));
        result.Messages[1].Notification.IsFromBot.ShouldBeTrue();
        result.Messages[1].Notification.Kind.ShouldBe(NetworkNotificationKind.DirectMessage);
    }

    [Test]
    public async Task Complete_defaults_to_true_and_a_missing_state_is_null()
    {
        var result = await ReadAsync("return { messages: [] };");

        result.Complete.ShouldBeTrue();
        result.State.ShouldBeNull();
    }

    [Test]
    public async Task A_state_over_2000_characters_or_a_result_without_messages_fails()
    {
        (await ReadAsync("return { messages: [], state: 'x'.repeat(2001) };")).Outcome.ShouldBe(PluginRunOutcome.Failed);
        (await ReadAsync("return { state: 'x' };")).Outcome.ShouldBe(PluginRunOutcome.Failed);
        (await ReadAsync("return { messages: [], state: 5 };")).Outcome.ShouldBe(PluginRunOutcome.Failed);
    }

    [Test]
    public async Task More_than_the_wanted_messages_are_cut_and_the_result_is_incomplete()
    {
        var result = await Runner(_clients).ReadAsync(
            Input(Module("return null;", "return { messages: [1,2,3].map(n => ({ id: String(n), kind: 'mention', createdUtc: '2026-12-15T10:00:00Z' })) };")),
            null, Now.AddDays(-1), 2, CancellationToken.None);

        result.Messages.Count.ShouldBe(2);
        result.Dropped.ShouldBe(1);
        result.Complete.ShouldBeFalse();
    }

    [Test]
    public async Task ReadOne_gets_id_and_conversation_and_null_means_gone()
    {
        var input = Input(Module("return null;", "return { messages: [] };",
            "return id === 'gone' ? null : { id: id, conversation: conversation, kind: 'direct', text: 'again', createdUtc: '2026-12-15T10:00:00Z' };"));
        var runner = Runner(_clients);

        var found = await runner.ReadOneAsync(input, "7", "c9", CancellationToken.None);
        var withoutConversation = await Runner(_clients).ReadOneAsync(
            Input(Module("return null;", "return { messages: [] };", "return conversation === null ? { id: id, kind: 'direct', createdUtc: '2026-12-15T10:00:00Z' } : null;")),
            "8", null, CancellationToken.None);
        var gone = await runner.ReadOneAsync(input, "gone", null, CancellationToken.None);

        found.Message!.Key.ShouldBe("c9|7");
        found.Message.Notification.Text.ShouldBe("again");
        gone.Outcome.ShouldBe(PluginRunOutcome.Ok);
        gone.Message.ShouldBeNull();
        withoutConversation.Message!.Key.ShouldBe("8");
        (await runner.ReadOneAsync(input, "..", null, CancellationToken.None)).Outcome.ShouldBe(PluginRunOutcome.Failed);
    }

    [TestCase("return { id: id, kind: 'direct', createdUtc: '2030-01-01T00:00:00Z' };")]
    [TestCase("return { id: id, kind: 'like', createdUtc: '2026-12-15T10:00:00Z' };")]
    [TestCase("return { id: 'other', kind: 'direct', createdUtc: '2026-12-15T10:00:00Z' };")]
    [TestCase("return { id: id, conversation: 'elsewhere', kind: 'direct', createdUtc: '2026-12-15T10:00:00Z' };")]
    [TestCase("return [{ id: id, kind: 'direct', createdUtc: '2026-12-15T10:00:00Z' }];")]
    [TestCase("return undefined;")]
    [TestCase("")]
    public async Task ReadOne_fails_and_logs_when_the_script_returns_anything_but_a_valid_message_or_null(string body)
    {
        var logger = new PluginListLogger<ChannelPluginRunner>();
        var runner = new ChannelPluginRunner(_clients, TimeProvider.System, logger, FastOptions);

        var result = await runner.ReadOneAsync(Input(Module("return null;", "return { messages: [] };", body)), "7", "c9", CancellationToken.None);

        result.Outcome.ShouldBe(PluginRunOutcome.Failed);
        result.Message.ShouldBeNull();
        logger.Lines.ShouldHaveSingleItem().ShouldContain("Failed");
    }

    [Test]
    public async Task Check_returning_undefined_fails_instead_of_refusing_the_credential()
    {
        (await CheckAsync("return undefined;")).Outcome.ShouldBe(PluginRunOutcome.Failed);
    }

    [Test]
    public async Task A_refused_run_logs_its_real_reason()
    {
        var logger = new PluginListLogger<ChannelPluginRunner>();
        var input = Input(Module("return { userId: 'u' };")) with
        {
            Secrets = new PluginSecretValues(new Dictionary<string, string> { ["token"] = "short" }),
        };

        await new ChannelPluginRunner(_clients, TimeProvider.System, logger, FastOptions).CheckAsync(input, CancellationToken.None);

        logger.Lines.ShouldHaveSingleItem().ShouldContain("SecretTooShort");
    }

    [Test]
    public async Task A_call_answers_status_and_json_and_html_to_text_works()
    {
        _answer = _ => PluginReplayHandler.Json("""{"text":"<p>Hello <b>you</b><script>x()</script><p>2&amp;3<br>end"}""", HttpStatusCode.NotFound);

        var result = await ReadAsync("""
            const answer = ctx.call('item', { path: { id: 8863 } });
            return { messages: [{ id: 's' + answer.status, kind: 'mention', text: auditus.htmlToText(answer.json.text), createdUtc: '2026-12-15T10:00:00Z' }] };
            """);

        result.Messages.ShouldHaveSingleItem().Notification.ItemId.ShouldBe("s404");
        result.Messages[0].Notification.Text.ShouldBe("Hello you\n\n2&3\nend");
        _transport.Requests.ShouldHaveSingleItem().Uri.AbsolutePath.ShouldBe("/v0/item/8863.json");
    }

    [Test]
    public async Task Network_waits_do_not_count_as_script_time()
    {
        _transport.Delay = TimeSpan.FromMilliseconds(700);

        var result = await CheckAsync("ctx.call('item', { path: { id: '1' } }); ctx.call('item', { path: { id: '2' } }); return { userId: 'u' };");

        result.Outcome.ShouldBe(PluginRunOutcome.Ok);
        _transport.Requests.Count.ShouldBe(2);
    }

    [Test]
    public async Task An_infinite_loop_ends_as_time_limit_also_at_module_top_level()
    {
        var watch = Stopwatch.StartNew();

        (await CheckAsync("while (true) {}")).Outcome.ShouldBe(PluginRunOutcome.TimeLimit);
        (await Runner(_clients).CheckAsync(Input("while (true) {}\n" + Module("return null;")), CancellationToken.None)).Outcome
            .ShouldBe(PluginRunOutcome.TimeLimit);
        (await CheckAsync("try { while (true) {} } catch (e) {} finally { return { userId: 'escaped' }; }")).Outcome
            .ShouldBe(PluginRunOutcome.TimeLimit);
        watch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(10));
    }

    [Test]
    public async Task A_memory_bomb_and_deep_recursion_fail_and_cannot_be_caught()
    {
        (await CheckAsync("const a = []; try { while (true) { a.push('x'.repeat(1000) + a.length); } } catch (e) { return { userId: 'caught' }; }"))
            .Outcome.ShouldBe(PluginRunOutcome.Failed);
        (await CheckAsync("const f = n => f(n + 1); try { f(0); } catch (e) { return { userId: 'caught' }; }"))
            .Outcome.ShouldBe(PluginRunOutcome.Failed);
    }

    [Test]
    public async Task A_catastrophic_regex_ends_as_time_limit()
    {
        (await CheckAsync("try { /^(a+)+$/.test('a'.repeat(40) + '!'); } catch (e) {} return { userId: 'u' };")).Outcome
            .ShouldBe(PluginRunOutcome.TimeLimit);
    }

    [Test]
    public async Task Host_objects_are_frozen_and_pollution_does_not_reach_the_next_run()
    {
        var first = await CheckAsync("""
            const tries = [];
            const attempt = (name, fn) => { try { fn(); tries.push(name + ':changed'); } catch (e) { tries.push(name + ':' + e.name); } };
            attempt('call', () => { ctx.call = () => 1; });
            attempt('settings', () => { ctx.settings.server = 'evil.example'; });
            attempt('auditus', () => { auditus.htmlToText = () => 'x'; });
            attempt('repeat', () => { String.prototype.repeat = () => 'x'; });
            Object.prototype.polluted = 'yes';
            return { userId: 'u', userName: tries.join(',') };
            """);
        var second = await CheckAsync("return { userId: 'u', userName: String(({}).polluted) };");

        first.Account!.UserName.ShouldBe("call:TypeError,settings:TypeError,auditus:TypeError,repeat:TypeError");
        second.Account!.UserName.ShouldBe("undefined");
    }

    [TestCase("return { userId: typeof System + typeof importNamespace + typeof require + typeof process + typeof ArrayBuffer + typeof Proxy + typeof ShadowRealm };", "undefinedundefinedundefinedundefinedundefinedundefinedundefined")]
    public async Task No_clr_or_buffer_globals_exist(string body, string expected)
    {
        (await CheckAsync(body)).Account!.UserId.ShouldBe(expected);
    }

    [TestCase("return { userId: String(eval('1')) };")]
    [TestCase("return { userId: String(new Function('return 1')()) };")]
    [TestCase("return { userId: String(ctx.call.constructor('return 1')()) };")]
    [TestCase("return { userId: String(ctx.call.constructor.constructor('return this')().System) };")]
    public async Task String_compilation_and_reaching_system_fail(string body)
    {
        (await CheckAsync(body)).Outcome.ShouldBe(PluginRunOutcome.Failed);
    }

    [Test]
    public async Task Imports_fail()
    {
        (await Runner(_clients).CheckAsync(Input("import x from 'fs';\n" + Module("return { userId: 'u' };")), CancellationToken.None))
            .Outcome.ShouldBe(PluginRunOutcome.Failed);
        (await CheckAsync("import('fs'); return { userId: 'u' };")).Outcome.ShouldBe(PluginRunOutcome.Failed);
    }

    [Test]
    public async Task A_missing_export_or_a_promise_result_fails()
    {
        (await Runner(_clients).CheckAsync(Input("export function check(ctx) { return { userId: 'u' }; }"), CancellationToken.None))
            .Outcome.ShouldBe(PluginRunOutcome.Failed);
        (await Runner(_clients).CheckAsync(
                Input("export async function check(ctx) { return { userId: 'u' }; }\nexport function read() {}\nexport function readOne() {}"),
                CancellationToken.None))
            .Outcome.ShouldBe(PluginRunOutcome.Failed);
    }

    [Test]
    public async Task An_undeclared_route_or_a_traversing_placeholder_ends_the_run_uncatchably()
    {
        (await CheckAsync("try { ctx.call('admin'); } catch (e) {} return { userId: 'u' };")).Outcome.ShouldBe(PluginRunOutcome.Failed);
        (await CheckAsync("try { ctx.call('item', { path: { id: '..' } }); } catch (e) {} return { userId: 'u' };")).Outcome
            .ShouldBe(PluginRunOutcome.Failed);
        (await CheckAsync("try { ctx.call('item', { path: { id: '1' }, headers: { Cookie: 'x' } }); } catch (e) {} return { userId: 'u' };")).Outcome
            .ShouldBe(PluginRunOutcome.Failed);
        _transport.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task After_a_401_the_script_can_neither_catch_nor_continue()
    {
        _answer = _ => PluginReplayHandler.Json("{}", HttpStatusCode.Unauthorized);

        var result = await CheckAsync("""
            try { ctx.call('list'); }
            catch (e) { ctx.call('item', { path: { id: 'retry' } }); return { userId: 'caught' }; }
            finally { ctx.call('item', { path: { id: 'finally' } }); return { userId: 'finally' }; }
            """);

        result.Outcome.ShouldBe(PluginRunOutcome.SignInRequired);
        result.Account.ShouldBeNull();
        _transport.Requests.ShouldHaveSingleItem().Uri.Host.ShouldBe("social.example");
    }

    [Test]
    public async Task A_429_ends_as_rate_limited_with_the_wait()
    {
        _answer = _ =>
        {
            var response = PluginReplayHandler.Json("{}", HttpStatusCode.TooManyRequests);
            response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(60));
            return response;
        };

        var result = await ReadAsync("try { ctx.call('item', { path: { id: '1' } }); } catch (e) {} return { messages: [] };");

        result.Outcome.ShouldBe(PluginRunOutcome.RateLimited);
        result.RetryAfterSeconds.ShouldBe(60);
    }

    [Test]
    public async Task The_21st_call_and_a_call_from_inside_a_call_end_the_run()
    {
        (await CheckAsync("for (let i = 0; i < 21; i++) { ctx.call('item', { path: { id: String(i) } }); } return { userId: 'u' };"))
            .Outcome.ShouldBe(PluginRunOutcome.Failed);
        _transport.Requests.Count.ShouldBe(20);

        _transport.Requests.Clear();
        (await CheckAsync("ctx.call('item', { path: { get id() { ctx.call('item', { path: { id: '2' } }); return '1'; } } }); return { userId: 'u' };"))
            .Outcome.ShouldBe(PluginRunOutcome.Failed);
        _transport.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_huge_or_deep_output_fails()
    {
        (await ReadAsync("return { messages: Array.from({ length: 1001 }, (_, n) => ({ id: String(n), kind: 'mention', createdUtc: '2026-12-15T10:00:00Z' })) };"))
            .Outcome.ShouldBe(PluginRunOutcome.Failed);
        (await ReadAsync("let o = {}; for (let i = 0; i < 40; i++) { o = { o }; } return { messages: [], deep: o };")).Outcome
            .ShouldBe(PluginRunOutcome.Failed);
        (await ReadAsync("return { messages: [], big: 'x'.repeat(3 * 1024 * 1024) + 'y'.repeat(2 * 1024 * 1024) };")).Outcome
            .ShouldBe(PluginRunOutcome.Failed);
    }

    [Test]
    public async Task A_getter_on_the_result_runs_under_the_limits()
    {
        (await CheckAsync("return { get userId() { while (true) {} } };")).Outcome.ShouldBe(PluginRunOutcome.TimeLimit);
    }

    [Test]
    public async Task The_secret_cannot_be_echoed_back_to_the_script()
    {
        _answer = request => PluginReplayHandler.Json("{\"echo\":\"" + request.Headers.Authorization + "\"}");

        var result = await CheckAsync("const a = ctx.call('list'); return { userId: 'u', userName: JSON.stringify(a.json) };");

        result.Outcome.ShouldBe(PluginRunOutcome.Failed);
        _transport.Requests.ShouldHaveSingleItem().Headers.ShouldContain(Secret);
    }

    [Test]
    public async Task A_secret_shorter_than_eight_characters_is_refused_before_any_run()
    {
        var input = Input(Module("ctx.call('item', { path: { id: '1' } }); return { userId: 'u' };")) with
        {
            Secrets = new PluginSecretValues(new Dictionary<string, string> { ["token"] = "short" }),
        };

        PluginSecretRules.TooShortField(input.Package.Manifest, new Dictionary<string, string> { ["token"] = "short" }).ShouldBe("token");
        PluginSecretRules.TooShortField(input.Package.Manifest, new Dictionary<string, string> { ["token"] = "longenough" }).ShouldBeNull();
        (await Runner(_clients).CheckAsync(input, CancellationToken.None)).Outcome.ShouldBe(PluginRunOutcome.Failed);
        _transport.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task Notes_reach_the_sink_of_the_dev_runner_only_with_valid_codes()
    {
        var notes = new List<string>();

        await CheckAsync("ctx.note('page.1'); ctx.note('bad code <x>'); ctx.note(5); return { userId: 'u' };", FastOptions with { NoteSink = notes.Add });
        await CheckAsync("ctx.note('ignored'); return { userId: 'u' };");

        notes.ShouldBe(["page.1"]);
    }

    [Test]
    public async Task A_cancellation_by_the_caller_propagates()
    {
        _transport.Delay = TimeSpan.FromSeconds(30);
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));

        await Should.ThrowAsync<OperationCanceledException>(() =>
            Runner(_clients).CheckAsync(Input(Module("ctx.call('list'); return { userId: 'u' };")), cancellation.Token));
    }

    [Test]
    public async Task A_run_over_the_wall_time_ends_as_time_limit()
    {
        _transport.Delay = TimeSpan.FromSeconds(30);

        var result = await CheckAsync("ctx.call('list'); return { userId: 'u' };", FastOptions with { WallTime = TimeSpan.FromMilliseconds(300) });

        result.Outcome.ShouldBe(PluginRunOutcome.TimeLimit);
    }
}
