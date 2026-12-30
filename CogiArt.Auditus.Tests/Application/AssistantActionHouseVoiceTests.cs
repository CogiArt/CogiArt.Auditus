// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Assistant.Actions;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models.Assistant;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// The assistant's change of the voice while the voice is chosen in the shared settings: no card, an open card and an undo are
/// refused, and nothing is written.
/// </summary>
[TestFixture]
public class AssistantActionHouseVoiceTests
{
    private const string Chosen = "supertonic:F4";
    private const string Wanted = "supertonic:M2";

    [Test]
    public async Task A_change_of_the_voice_is_refused_without_a_card()
    {
        var world = new ActionTestWorld();
        world.House.Voice = Chosen;

        var result = await world.Proposer()
            .ProposeAsync(new AssistantActionRequest(AssistantActionKind.ReplyVoice, [], Wanted), CancellationToken.None);

        result.Success.ShouldBeFalse();
        result.ErrorCode.ShouldBe(AssistantSkillErrors.VoiceChosenInSharedSettings);
        world.Store.Current().ShouldBeNull();
        world.Commands.ShouldBeEmpty();
    }

    [Test]
    public async Task A_card_that_was_already_open_is_refused_when_confirmed()
    {
        var world = new ActionTestWorld();
        await world.Proposer()
            .ProposeAsync(new AssistantActionRequest(AssistantActionKind.ReplyVoice, [], Wanted), CancellationToken.None);
        var pending = world.Store.Current().ShouldNotBeNull();
        world.House.Voice = Chosen;

        var execution = await world.Service().ConfirmAsync(pending.Id, AssistantActionOrigin.ConfirmIcon, CancellationToken.None);

        execution.ShouldNotBeNull().Result.Outcome.ShouldBe(AssistantActionOutcome.Refused);
        execution.Result.VoiceAtHouse.ShouldBeTrue();
        world.Commands.ShouldBeEmpty();
    }

    [Test]
    public async Task An_earlier_change_of_the_voice_cannot_be_undone()
    {
        var world = new ActionTestWorld();
        var done = await world.Executor().ExecuteAsync(
            new PendingAssistantAction(Guid.NewGuid(), AssistantActionKind.ReplyVoice, [], Wanted, null, ActionTestWorld.Start.UtcDateTime),
            AssistantActionOrigin.ConfirmIcon, CancellationToken.None);
        world.Commands.Clear();
        world.House.Voice = Chosen;

        var undone = await world.Executor().UndoAsync(done.LogId!.Value, CancellationToken.None);

        undone.ShouldNotBeNull().Outcome.ShouldBe(AssistantActionOutcome.Refused);
        undone.VoiceAtHouse.ShouldBeTrue();
        world.Commands.ShouldBeEmpty();
    }
}
