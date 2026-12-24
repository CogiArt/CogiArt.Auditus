// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Common.Api.Speech;

namespace CogiArt.Auditus.Api.Application.Constants;

/// <summary>
/// The settings that a route and an assistant action can both change and that a session restricted to the recovery way may change by
/// neither: the reading schedule, the speech settings with the reply voice, and switching spoken replies on (switching them off is
/// allowed). The speech routes of the library get their session rule from this list, the executor of the assistant's actions refuses
/// its actions from it.
/// </summary>
public static class RecoveryRefusedSettings
{
    private const string PollingRoute = "api/settings/polling";

    public static readonly IReadOnlyList<RecoveryRefusedSetting> All =
    [
        new(PollingRoute, [AssistantActionKind.AutomaticReading, AssistantActionKind.ReadingInterval]),
        new(SpeechRoutes.Settings, [AssistantActionKind.ReplyVoice]),
        new(SpeechRoutes.SpokenReplies, [AssistantActionKind.SpokenReplies], SwitchingOffAllowed: true),
    ];

    public static bool Refuses(AssistantActionKind kind, string? wanted) =>
        All.Any(setting => setting.Actions.Contains(kind)
            && !(setting.SwitchingOffAllowed && string.Equals(wanted, AssistantActionDefaults.False, StringComparison.Ordinal)));

    public static bool RefusesPut(string? route) => All.Any(setting => !setting.SwitchingOffAllowed && IsRoute(setting, route));

    public static bool AllowsOnlySwitchingOff(string? route) =>
        All.Any(setting => setting.SwitchingOffAllowed && IsRoute(setting, route));

    private static bool IsRoute(RecoveryRefusedSetting setting, string? route) =>
        string.Equals(setting.PutRoute, route?.TrimStart('/'), StringComparison.Ordinal);
}
