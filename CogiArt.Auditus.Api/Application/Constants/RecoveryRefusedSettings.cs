// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Common.Api.Speech;

namespace CogiArt.Auditus.Api.Application.Constants;

/// <summary>
/// The settings that a route and an assistant action can both change and that a session restricted to the recovery way may change by
/// neither: the reading schedule, the speech settings with the reply voice, and spoken replies. The speech routes of the library get
/// their session policy from this list, the executor of the assistant's actions refuses its actions from it.
/// </summary>
public static class RecoveryRefusedSettings
{
    private const string PollingRoute = "api/settings/polling";

    public static readonly IReadOnlyList<RecoveryRefusedSetting> All =
    [
        new(PollingRoute, [AssistantActionKind.AutomaticReading, AssistantActionKind.ReadingInterval]),
        new(SpeechRoutes.Settings, [AssistantActionKind.ReplyVoice]),
        new(SpeechRoutes.SpokenReplies, [AssistantActionKind.SpokenReplies]),
    ];

    public static bool Refuses(AssistantActionKind kind) => All.Any(setting => setting.Actions.Contains(kind));

    public static bool RefusesPut(string? route) =>
        All.Any(setting => string.Equals(setting.PutRoute, route?.TrimStart('/'), StringComparison.Ordinal));
}
