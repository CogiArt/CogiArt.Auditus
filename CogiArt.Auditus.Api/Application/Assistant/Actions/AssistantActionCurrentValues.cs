// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Enums;
using Microsoft.Extensions.Options;

namespace CogiArt.Auditus.Api.Application.Assistant.Actions;

/// <summary>
/// Reads the effective value of a setting action straight from the stored rows merged with the configuration (never a value cached
/// for the request), in the stored form of its kind; and tells whether the server configuration has switched automatic reading off, so
/// a change of its switch or interval would have no effect. It also tells whether the voice is chosen in the shared settings.
/// </summary>
/// <param name="settings">Reads the settings row</param>
/// <param name="options">The configured fallback values</param>
/// <param name="speech">Reads the speech settings row</param>
/// <param name="speechTarget">Supplies the speech defaults</param>
/// <param name="schedule">Gives the owner's switch and the effective interval of automatic reading</param>
/// <param name="house">The voice of the shared settings</param>
public sealed class AssistantActionCurrentValues(
    IAuditusSettingsRepository settings,
    IOptions<AuditusOptions> options,
    ISpeechSettingsRepository speech,
    LocalSpeechTarget speechTarget,
    IPollingScheduleProvider schedule,
    IHouseVoice house)
{
    public async Task<bool> ChosenAtHouseAsync(AssistantActionKind kind, CancellationToken cancellationToken) =>
        kind == AssistantActionKind.ReplyVoice && await house.CurrentAsync(cancellationToken) is not null;

    public async Task<bool> SwitchedOffByServerAsync(AssistantActionKind kind, CancellationToken cancellationToken) =>
        kind is AssistantActionKind.AutomaticReading or AssistantActionKind.ReadingInterval
        && (await schedule.GetAsync(cancellationToken)).DisabledByServer;

    public async Task<string?> ReadAsync(AssistantActionKind kind, CancellationToken cancellationToken)
    {
        switch (kind)
        {
            case AssistantActionKind.DailyTokenLimit:
            case AssistantActionKind.NoteLanguage:
                var effective = EffectiveAuditusSettingsRule.Resolve(await settings.FindAsync(cancellationToken), options.Value);
                return kind == AssistantActionKind.DailyTokenLimit
                    ? AssistantActionValueRules.Budget(effective.DailyTokenBudget)
                    : effective.NoteLanguage;
            case AssistantActionKind.SpokenReplies:
            case AssistantActionKind.ReplyVoice:
                var voice = speechTarget.Resolve(await speech.FindAsync(cancellationToken));
                return kind == AssistantActionKind.SpokenReplies
                    ? AssistantActionValueRules.Flag(voice.SpokenReplies)
                    : voice.ReplyVoice;
            case AssistantActionKind.AutomaticReading:
            case AssistantActionKind.ReadingInterval:
                var polling = await schedule.GetAsync(cancellationToken);
                return kind == AssistantActionKind.AutomaticReading
                    ? AssistantActionValueRules.Flag(polling.AutoPollingEnabled)
                    : AssistantActionValueRules.Interval(polling.PollIntervalMinutes);
            default:
                return null;
        }
    }
}
