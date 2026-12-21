// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text;
using System.Text.Json;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;
using CogiArt.Auditus.Api.Infrastructure.ChannelPlugins;
using CogiArt.Auditus.Api.Infrastructure.Network;
using Shouldly;

namespace CogiArt.Auditus.Tests.ChannelPlugins;

/// <summary>
/// The guarded plugin client: the allow-list is bound per request (none means refused), calls are planned only from declared routes,
/// the host injects the credential, and 401, 429, redirects, 5xx, transport failures, oversized and secret-echoing answers end the run.
/// </summary>
[TestFixture]
public class PluginHttpGatewayTests
{
    private const string Secret = "secret-token-marker-0123456789";
    private const string ItemAnswer = """{"id":8863,"by":"dhouston"}""";

    private static readonly IReadOnlyDictionary<string, string> Settings =
        new Dictionary<string, string> { ["server"] = "Social.Example", ["user"] = "owner" };

    private static readonly PluginSecretValues Secrets = new(new Dictionary<string, string> { ["token"] = Secret });

    private PluginReplayHandler _transport = null!;
    private StandalonePluginHttpClientFactory _clients = null!;
    private Func<HttpRequestMessage, HttpResponseMessage> _answer = null!;

    [SetUp]
    public void SetUp()
    {
        _answer = _ => PluginReplayHandler.Json(ItemAnswer);
        _transport = new PluginReplayHandler(request => _answer(request));
        _clients = new StandalonePluginHttpClientFactory(_transport);
    }

    [TearDown]
    public void TearDown()
    {
        _clients.Dispose();
        _transport.Dispose();
    }

    private static PluginManifest Manifest(string manifest = PluginZip.Manifest) =>
        new PluginPackageReader(null, new PluginScriptShape()).Read(PluginZip.WithManifest(manifest)).Package!.Manifest;

    private static PluginCall Call(
        string route, (string, string)[]? path = null, (string, string)[]? query = null, (string, string)[]? body = null) =>
        new(
            route,
            (path ?? []).Select(pair => KeyValuePair.Create(pair.Item1, pair.Item2)).ToList(),
            (query ?? []).Select(pair => KeyValuePair.Create(pair.Item1, pair.Item2)).ToList(),
            (body ?? []).Select(pair => KeyValuePair.Create(pair.Item1, JsonDocument.Parse(pair.Item2).RootElement.Clone())).ToList());

    private Task<PluginHttpReply> SendAsync(PluginCall call, PluginManifest? manifest = null, CancellationToken cancellationToken = default) =>
        new PluginHttpGateway(_clients).SendAsync(
            PluginRequestPlanner.Plan(manifest ?? Manifest(), Settings, Secrets, call),
            PluginSecretEcho.Of(manifest ?? Manifest(), Settings, Secrets),
            new PluginAnswerBudget(),
            cancellationToken);

    private async Task<PluginRunOutcome> EndOfAsync(PluginCall call, PluginManifest? manifest = null)
    {
        var ended = await Should.ThrowAsync<Exception>(() => SendAsync(call, manifest));
        var pluginEnd = ended.ShouldBeOfType<PluginRunEndedException>();
        pluginEnd.Message.ShouldNotContain(Secret);
        return pluginEnd.Outcome;
    }

    [Test]
    public async Task A_request_without_a_bound_allow_list_is_refused_by_the_shared_client()
    {
        using var client = _clients.CreateClient(ChannelPluginHttpConstants.HttpClientName);

        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(() =>
            client.GetAsync("https://hacker-news.firebaseio.com/v0/item/1.json"));
        _transport.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_handler_with_its_own_list_ignores_a_list_bound_to_the_request()
    {
        var own = new ReadOnlyHttpAllowList(
            [new AllowedRoute(HttpMethod.Get, "fixed")], new Dictionary<string, Func<string, bool>>(), host => host == "fixed.example");
        var wide = new ReadOnlyHttpAllowList(
            [new AllowedRoute(HttpMethod.Get, "other")], new Dictionary<string, Func<string, bool>>(), _ => true);
        using var invoker = new HttpMessageInvoker(
            new ReadOnlyRequestGuardHandler(own, new HashSet<string>()) { InnerHandler = _transport }, disposeHandler: false);
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://any.example/other");
        request.Options.Set(ReadOnlyRequestGuardHandler.AllowListOption, wide);

        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(() => invoker.SendAsync(request, CancellationToken.None));
        _transport.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_get_route_is_sent_with_its_placeholder_and_without_a_credential()
    {
        var reply = await SendAsync(Call("item", path: [("id", "8863")]));

        reply.Status.ShouldBe(200);
        reply.Json.ShouldBe(ItemAnswer);
        var sent = _transport.Requests.ShouldHaveSingleItem();
        sent.Method.ShouldBe(HttpMethod.Get);
        sent.Uri.ToString().ShouldBe("https://hacker-news.firebaseio.com/v0/item/8863.json");
        sent.Headers.ShouldNotContain("Authorization");
        sent.Headers.ShouldContain("User-Agent: CogiArt.Auditus");
        sent.Headers.ShouldContain("Accept: application/json");
    }

    [Test]
    public async Task A_post_route_goes_to_the_host_field_with_a_json_body_and_the_bearer()
    {
        await SendAsync(Call("list", body: [("limit", "5")]));

        var sent = _transport.Requests.ShouldHaveSingleItem();
        sent.Method.ShouldBe(HttpMethod.Post);
        sent.Uri.ToString().ShouldBe("https://social.example/api/list");
        sent.Body.ShouldBe("""{"limit":5}""");
        sent.Headers.ShouldContain("Authorization: Bearer " + Secret);
    }

    [Test]
    public async Task A_post_without_body_values_sends_an_empty_object()
    {
        await SendAsync(Call("list"));

        _transport.Requests.ShouldHaveSingleItem().Body.ShouldBe("{}");
    }

    [Test]
    public async Task Header_basic_and_body_credentials_are_put_in_by_the_host()
    {
        var header = Manifest(PluginZip.Manifest.Replace(
            "\"type\": \"bearer\", \"secret\": \"token\"", "\"type\": \"header\", \"header\": \"X-Api-Key\", \"prefix\": \"Key \", \"secret\": \"token\"",
            StringComparison.Ordinal));
        var basic = Manifest(PluginZip.Manifest.Replace(
            "\"type\": \"bearer\", \"secret\": \"token\"", "\"type\": \"basic\", \"user\": \"user\", \"secret\": \"token\"", StringComparison.Ordinal));
        var body = Manifest(PluginZip.Manifest.Replace(
            "\"type\": \"bearer\", \"secret\": \"token\"", "\"type\": \"body\", \"key\": \"i\", \"secret\": \"token\"", StringComparison.Ordinal));

        await SendAsync(Call("list"), header);
        await SendAsync(Call("list"), basic);
        await SendAsync(Call("list", body: [("limit", "1")]), body);

        _transport.Requests[0].Headers.ShouldContain("X-Api-Key: Key " + Secret);
        _transport.Requests[1].Headers.ShouldContain(
            "Authorization: Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("owner:" + Secret)));
        _transport.Requests[2].Body.ShouldBe("{\"limit\":1,\"i\":\"" + Secret + "\"}");
        _transport.Requests[2].Headers.ShouldNotContain("Authorization");
    }

    [Test]
    public async Task A_script_may_not_set_the_body_key_of_the_credential()
    {
        var body = Manifest(PluginZip.Manifest.Replace(
            "\"type\": \"bearer\", \"secret\": \"token\"", "\"type\": \"body\", \"key\": \"i\", \"secret\": \"token\"", StringComparison.Ordinal));

        (await EndOfAsync(Call("list", body: [("i", "\"mine\"")]), body)).ShouldBe(PluginRunOutcome.Failed);
        _transport.Requests.ShouldBeEmpty();
    }

    [TestCase("undeclared")]
    public async Task An_undeclared_route_ends_the_run_as_failed(string route)
    {
        (await EndOfAsync(Call(route))).ShouldBe(PluginRunOutcome.Failed);
        _transport.Requests.ShouldBeEmpty();
    }

    [TestCase("..")]
    [TestCase(".")]
    [TestCase("../../admin")]
    [TestCase("a/b")]
    [TestCase("%2e%2e")]
    [TestCase("a?b=1")]
    [TestCase("")]
    public async Task A_path_value_outside_the_safe_characters_ends_the_run(string value)
    {
        (await EndOfAsync(Call("item", path: [("id", value)]))).ShouldBe(PluginRunOutcome.Failed);
        _transport.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task Missing_extra_or_undeclared_values_end_the_run()
    {
        (await EndOfAsync(Call("item"))).ShouldBe(PluginRunOutcome.Failed);
        (await EndOfAsync(Call("item", path: [("id", "1"), ("other", "2")]))).ShouldBe(PluginRunOutcome.Failed);
        (await EndOfAsync(Call("item", path: [("id", "1")], query: [("token", "x")]))).ShouldBe(PluginRunOutcome.Failed);
        (await EndOfAsync(Call("item", path: [("id", "1")], body: [("limit", "1")]))).ShouldBe(PluginRunOutcome.Failed);
        (await EndOfAsync(Call("list", body: [("other", "1")]))).ShouldBe(PluginRunOutcome.Failed);
        (await EndOfAsync(Call("list", query: [("limit", "1")]))).ShouldBe(PluginRunOutcome.Failed);
        _transport.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_declared_query_key_is_escaped_and_sent()
    {
        var manifest = Manifest(PluginZip.Manifest.Replace("\"query\": []", "\"query\": [\"q\"]", StringComparison.Ordinal));

        await SendAsync(Call("item", path: [("id", "1")], query: [("q", "a b&c=d")]), manifest);

        _transport.Requests.ShouldHaveSingleItem().Uri.AbsoluteUri.ShouldBe("https://hacker-news.firebaseio.com/v0/item/1.json?q=a%20b%26c%3Dd");
    }

    [TestCase("10.0.0.1")]
    [TestCase("localhost")]
    [TestCase("")]
    public async Task A_host_field_that_is_no_public_host_ends_the_run(string server)
    {
        var settings = new Dictionary<string, string> { ["server"] = server };

        Should.Throw<PluginRunEndedException>(() => PluginRequestPlanner.Plan(Manifest(), settings, Secrets, Call("list")))
            .Outcome.ShouldBe(PluginRunOutcome.Failed);
        await Task.CompletedTask;
    }

    [Test]
    public void A_missing_secret_ends_the_run_as_sign_in_required()
    {
        Should.Throw<PluginRunEndedException>(() => PluginRequestPlanner.Plan(Manifest(), Settings, PluginSecretValues.None, Call("list")))
            .Outcome.ShouldBe(PluginRunOutcome.SignInRequired);
    }

    [TestCase(HttpStatusCode.Unauthorized, PluginRunOutcome.SignInRequired)]
    [TestCase(HttpStatusCode.TooManyRequests, PluginRunOutcome.RateLimited)]
    [TestCase(HttpStatusCode.Found, PluginRunOutcome.Unavailable)]
    [TestCase(HttpStatusCode.MovedPermanently, PluginRunOutcome.Unavailable)]
    [TestCase(HttpStatusCode.InternalServerError, PluginRunOutcome.Unavailable)]
    [TestCase(HttpStatusCode.BadGateway, PluginRunOutcome.Unavailable)]
    public async Task The_host_ends_the_run_on_these_statuses(HttpStatusCode status, PluginRunOutcome expected)
    {
        _answer = _ => PluginReplayHandler.Json("{}", status);

        (await EndOfAsync(Call("item", path: [("id", "1")]))).ShouldBe(expected);
    }

    [Test]
    public async Task A_rate_limit_carries_the_retry_after()
    {
        _answer = _ =>
        {
            var response = PluginReplayHandler.Json("{}", HttpStatusCode.TooManyRequests);
            response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(30));
            return response;
        };

        var ended = await Should.ThrowAsync<PluginRunEndedException>(() => SendAsync(Call("item", path: [("id", "1")])));

        ended.RetryAfterSeconds.ShouldBe(30);
    }

    [TestCase(HttpStatusCode.Forbidden)]
    [TestCase(HttpStatusCode.NotFound)]
    [TestCase(HttpStatusCode.Created)]
    [TestCase(HttpStatusCode.BadRequest)]
    public async Task Other_statuses_reach_the_script_with_their_json(HttpStatusCode status)
    {
        _answer = _ => PluginReplayHandler.Json("""{"error":"x"}""", status);

        var reply = await SendAsync(Call("item", path: [("id", "1")]));

        reply.Status.ShouldBe((int)status);
        reply.Json.ShouldBe("""{"error":"x"}""");
    }

    [Test]
    public async Task A_body_that_is_no_json_reaches_the_script_as_null()
    {
        _answer = _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<html>", Encoding.UTF8, "text/html") };
        (await SendAsync(Call("item", path: [("id", "1")]))).Json.ShouldBeNull();

        _answer = _ => PluginReplayHandler.Json("{ not json");
        (await SendAsync(Call("item", path: [("id", "1")]))).Json.ShouldBeNull();

        _answer = _ => PluginReplayHandler.Json(new string('[', 100) + new string(']', 100));
        (await SendAsync(Call("item", path: [("id", "1")]))).Json.ShouldBeNull();
    }

    [Test]
    public async Task An_answer_over_one_MiB_ends_the_run()
    {
        _answer = _ => PluginReplayHandler.Json("\"" + new string('a', 1024 * 1024) + "\"");

        (await EndOfAsync(Call("item", path: [("id", "1")]))).ShouldBe(PluginRunOutcome.Unavailable);
    }

    [Test]
    public async Task An_answer_that_echoes_the_secret_ends_the_run()
    {
        _answer = _ => PluginReplayHandler.Json("""{"echo":"Bearer """ + Secret + "\"}");

        (await EndOfAsync(Call("list"))).ShouldBe(PluginRunOutcome.Failed);
    }

    [TestCase("{\"echo\":\"\\u0073ecret-token-marker-0123456789\"}")]
    [TestCase("{\"\\u0073ecret-token-marker-0123456789\":1}")]
    [TestCase("{\"echo\":[\"Token %73ecret-token-marker-0123456789\"]}")]
    [TestCase("{\"echo\":\"secret%2Dtoken%2dmarker-0123456789\"}")]
    public async Task An_answer_that_echoes_the_secret_in_an_escaped_form_ends_the_run(string answer)
    {
        _answer = _ => PluginReplayHandler.Json(answer);

        (await EndOfAsync(Call("item", path: [("id", "1")]))).ShouldBe(PluginRunOutcome.Failed);
    }

    [Test]
    public async Task An_answer_that_echoes_the_basic_value_of_another_route_ends_the_run()
    {
        var basic = Manifest(PluginZip.Manifest.Replace(
            "\"type\": \"bearer\", \"secret\": \"token\"", "\"type\": \"basic\", \"user\": \"user\", \"secret\": \"token\"", StringComparison.Ordinal));
        var value = Convert.ToBase64String(Encoding.UTF8.GetBytes("owner:" + Secret));
        _answer = _ => PluginReplayHandler.Json("{\"echo\":\"" + value.Replace("/", "\\/", StringComparison.Ordinal) + "\"}");

        (await EndOfAsync(Call("item", path: [("id", "1")]), basic)).ShouldBe(PluginRunOutcome.Failed);
    }

    [Test]
    public async Task A_transport_failure_ends_the_run_as_unavailable()
    {
        _answer = _ => throw new HttpRequestException("connection refused " + Secret);

        (await EndOfAsync(Call("list"))).ShouldBe(PluginRunOutcome.Unavailable);
    }

    [Test]
    public async Task A_cancellation_by_the_caller_propagates()
    {
        using var cancellation = new CancellationTokenSource();
        _transport.Delay = TimeSpan.FromSeconds(10);
        cancellation.CancelAfter(TimeSpan.FromMilliseconds(50));

        await Should.ThrowAsync<OperationCanceledException>(() => SendAsync(Call("list"), cancellationToken: cancellation.Token));
    }

    [Test]
    public void The_secret_values_never_print()
    {
        Secrets.ToString().ShouldNotContain(Secret);
        new PluginRunInput(new PluginPackageReader(null, new PluginScriptShape()).Read(PluginZip.Valid()).Package!, Settings, Secrets, null).ToString()
            .ShouldNotContain(Secret);
    }
}
