// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.CompilerServices;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Interfaces;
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

    /// <summary>Entries of the log that only saving on a settings page writes; the assistant has no action for them.</summary>
    private static readonly AssistantActionKind[] NoAction =
    [
        AssistantActionKind.BriefingSentence,
        AssistantActionKind.BriefingPause,
        AssistantActionKind.NotificationLanguage,
    ];

    [Test]
    public void No_skill_of_the_assistant_stands_behind_an_entry_of_a_settings_page() =>
        typeof(IAssistantActionSkill).Assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false } && typeof(IAssistantActionSkill).IsAssignableFrom(type))
            .Select(type => ((IAssistantActionSkill)RuntimeHelpers.GetUninitializedObject(type)).ActionKind)
            .ShouldBe(Allowed.Concat(Refused), ignoreOrder: true);

    [Test]
    public void Every_action_is_decided_for_the_session_of_an_emergency_link() =>
        Allowed.Concat(Refused).Concat(NoAction).ShouldBe(Enum.GetValues<AssistantActionKind>(), ignoreOrder: true);

    [Test]
    public void The_executor_refuses_exactly_the_actions_entered_as_refused() =>
        Enum.GetValues<AssistantActionKind>().Where(kind => RecoveryRefusedSettings.Refuses(kind, bool.TrueString))
            .ShouldBe(Refused, ignoreOrder: true);
}
