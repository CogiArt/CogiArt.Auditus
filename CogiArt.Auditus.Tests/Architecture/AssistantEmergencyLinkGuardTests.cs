// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using Shouldly;

namespace CogiArt.Auditus.Tests.Architecture;

/// <summary>
/// Every action of the assistant is entered here as allowed or refused for the session of an emergency link, so a new action is
/// decided before it ships. That session is always restricted, so a refused action is one the restriction of the executor covers.
/// </summary>
[TestFixture]
public class AssistantEmergencyLinkGuardTests
{
    private static readonly AssistantActionKind[] Allowed =
    [
        AssistantActionKind.FetchNow,
        AssistantActionKind.NotesDone,
        AssistantActionKind.NotesKeptOpen,
        AssistantActionKind.DailyTokenLimit,
        AssistantActionKind.NoteLanguage,
    ];

    private static readonly AssistantActionKind[] Refused =
    [
        AssistantActionKind.SpokenReplies,
        AssistantActionKind.ReplyVoice,
        AssistantActionKind.AutomaticReading,
        AssistantActionKind.ReadingInterval,
    ];

    [Test]
    public void Every_action_is_decided_for_the_session_of_an_emergency_link() =>
        Allowed.Concat(Refused).ShouldBe(Enum.GetValues<AssistantActionKind>(), ignoreOrder: true);

    [Test]
    public void The_executor_refuses_exactly_the_actions_entered_as_refused() =>
        Enum.GetValues<AssistantActionKind>().Where(kind => RecoveryRefusedSettings.Refuses(kind, bool.TrueString))
            .ShouldBe(Refused, ignoreOrder: true);
}
