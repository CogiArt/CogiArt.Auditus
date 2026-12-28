// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using CogiArt.Auditus.Api.Application.Assistant.Skills;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Mcp;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Tests.Infrastructure;
using CogiArt.Auditus.Api.Domain.Services.Assistant.Pseudonymization;
using CogiArt.Auditus.Tests.Api;
using CogiArt.Common.Api.Mcp.Tokens;
using NSubstitute;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// The values handed back beside a masked result: only to the token root issued for Ratio on an installation that serves programs on
/// the same server, only for the kinds in the one list, only for the tokens the call itself wrote, never inside the result.
/// </summary>
[TestFixture]
public class McpReadableNamesTests
{
    private const string Person = "Vera Testname";
    private const string Other = "Otto Testmann";
    private const string Address = "vera.testname@example.org";
    private const string ListName = "list_people";
    private const string OtherName = "list_others";

    private McpPseudonymMapStore _maps = null!;
    private IMcpTokenRepository _tokens = null!;
    private Guid _ratioToken;

    [SetUp]
    public void SetUp()
    {
        _maps = new McpPseudonymMapStore(new AdjustableTimeProvider(new DateTimeOffset(2026, 12, 3, 9, 0, 0, TimeSpan.Zero)), () => 0);
        _ratioToken = Guid.NewGuid();
        _tokens = Substitute.For<IMcpTokenRepository>();
        _tokens.FindIssuedForAsync(McpDefaults.RatioApp, Arg.Any<CancellationToken>())
            .Returns(_ => new McpAccessToken { Id = _ratioToken, IssuedFor = McpDefaults.RatioApp });
    }

    [Test]
    public async Task The_token_issued_for_ratio_gets_the_names_of_the_call_beside_an_unchanged_result()
    {
        var result = await CallAsync(_ratioToken, sameMachine: true, List(ListName, Person, Address));
        var plain = await CallAsync(Guid.NewGuid(), sameMachine: true, List(ListName, Person, Address));

        var names = result.ReadableNames.ShouldNotBeNull();
        names.Select(pair => (pair.Key, pair.Value!.GetValue<string>())).ShouldBe([("NAME-0001", Person)]);
        result.Data!.ToJsonString().ShouldNotContain("Testname");
        result.Data!.ToJsonString().ShouldBe(plain.Data!.ToJsonString());
        names.ToJsonString().ShouldNotContain(Address);
    }

    [Test]
    public async Task Any_other_token_gets_none_and_neither_does_an_installation_without_programs_on_the_same_server()
    {
        (await CallAsync(Guid.NewGuid(), sameMachine: true, List(ListName, Person))).ReadableNames.ShouldBeNull();
        (await CallAsync(_ratioToken, sameMachine: false, List(ListName, Person))).ReadableNames.ShouldBeNull();
        (await CallAsync(_ratioToken, sameMachine: true, List(ListName, Person), masked: false)).ReadableNames.ShouldBeNull();
    }

    [Test]
    public async Task Only_the_tokens_written_by_this_call_are_named_and_an_earlier_token_comes_again_when_written_again()
    {
        var first = await CallAsync(_ratioToken, sameMachine: true, List(ListName, Person));
        var second = await CallAsync(_ratioToken, sameMachine: true, List(OtherName, Other));
        var third = await CallAsync(_ratioToken, sameMachine: true, List(ListName, Person));

        first.ReadableNames!.Select(pair => pair.Key).ShouldBe(["NAME-0001"]);
        second.ReadableNames!.Select(pair => pair.Key).ShouldBe(["NAME-0002"]);
        third.ReadableNames!.Select(pair => pair.Key).ShouldBe(["NAME-0001"]);
    }

    [Test]
    public async Task A_masked_call_without_names_carries_an_empty_list()
    {
        var result = await CallAsync(_ratioToken, sameMachine: true, List(ListName, "no person here"));

        result.ReadableNames.ShouldNotBeNull().Count.ShouldBe(0);
    }

    [Test]
    public async Task A_name_value_that_holds_another_kind_of_value_comes_as_its_token_without_the_value()
    {
        var sender = new ConfigurableAssistantSkill(
            ListName, McpExposure.Read,
            (_, _) => Task.FromResult(SkillResult.Ok(new { SenderName = $"Zed Unbekannt {Address}" })));

        var result = await CallAsync(_ratioToken, sameMachine: true, sender);

        var names = result.ReadableNames.ShouldNotBeNull();
        names.Select(pair => (pair.Key, pair.Value!.GetValue<string>())).ShouldBe([("NAME-0001", string.Empty)]);
        names.ToJsonString().ShouldNotContain("@");
    }

    [Test]
    public async Task The_number_of_names_of_one_call_is_capped()
    {
        var people = Enumerable.Range(0, McpDefaults.MaxReadableNames + 5).Select(index => $"Vor{Letters(index)} Nach{Letters(index)}").ToArray();
        var skill = List(ListName, people);

        var result = await CallAsync(_ratioToken, sameMachine: true, skill, dictionary: PseudonymDictionary.Build(people, [], []));

        var names = result.ReadableNames.ShouldNotBeNull();
        names.Count.ShouldBe(people.Length);
        names.Count(pair => pair.Value!.GetValue<string>().Length > 0).ShouldBe(McpDefaults.MaxReadableNames);
    }

    [Test]
    public void The_only_kind_handed_back_is_the_name()
    {
        McpDefaults.ReadableKinds.ShouldBe([PseudonymKind.Name]);
    }

    private static string Letters(int number) =>
        string.Concat(number.ToString("D4", CultureInfo.InvariantCulture).Select(digit => (char)('a' + (digit - '0'))));

    private static ConfigurableAssistantSkill List(string name, params string[] texts) =>
        new(name, McpExposure.Read, (_, _) => Task.FromResult(SkillResult.Ok(new { Items = texts })));

    private async Task<McpToolCallResult> CallAsync(
        Guid tokenId, bool sameMachine, IAssistantSkill skill, bool masked = true, PseudonymDictionary? dictionary = null)
    {
        var source = new FixedPseudonymDictionarySource(dictionary ?? PseudonymDictionary.Build([Person, Other], [], []));
        var handler = new McpSkillCallHandler(
            new McpSessionFactory(source, _maps),
            _maps,
            new McpTokenCallGate(McpCallLimits.Default),
            McpCallLimits.Default,
            new McpReadableNames(new McpSameMachineAccess(sameMachine), _tokens),
            new CapturingLogger<McpSkillCallHandler>(new LogCapture()));

        return await handler.CallAsync(
            new McpCallContext(tokenId, masked, McpProtocolEra.Modern), skill, new Dictionary<string, JsonElement>(), CancellationToken.None);
    }
}
