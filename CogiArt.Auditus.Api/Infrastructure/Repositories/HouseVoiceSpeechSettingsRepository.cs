// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Auditus.Api.Application.Interfaces;

namespace CogiArt.Auditus.Api.Infrastructure.Repositories;

/// <summary>
/// Lays the voice of the shared settings over the speech settings while it applies: whoever reads gets that voice, everything else
/// stays as the library's repository answers. Writes pass through unchanged, so the stored voice stays the one chosen here.
/// </summary>
/// <param name="settings">The library's repository</param>
/// <param name="house">The voice of the shared settings</param>
/// <param name="target">Names the engine while no row is stored</param>
public sealed class HouseVoiceSpeechSettingsRepository(
    ISpeechSettingsRepository settings, IHouseVoice house, LocalSpeechTarget target) : ISpeechSettingsRepository
{
    public async Task<SpeechSetting?> FindAsync(CancellationToken cancellationToken)
    {
        var stored = await settings.FindAsync(cancellationToken);
        if (await house.CurrentAsync(cancellationToken) is not { } voice)
        {
            return stored;
        }

        return new SpeechSetting
        {
            Id = stored?.Id ?? SpeechFieldLimits.SingleRowId,
            Engine = stored?.Engine ?? target.Resolve(null).Engine,
            SpokenReplies = stored?.SpokenReplies,
            ReplyVoice = voice,
            AiCorrection = stored?.AiCorrection,
            Cleanup = stored?.Cleanup,
            RecognitionModel = stored?.RecognitionModel,
            SpeechPauseMs = stored?.SpeechPauseMs,
            UpdatedUtc = stored?.UpdatedUtc ?? default,
        };
    }

    public Task SaveAsync(
        SpeechEngine engine, bool? spokenReplies, string? replyVoice, bool? aiCorrection, bool? cleanup, string? recognitionModel,
        DateTime updatedUtc, CancellationToken cancellationToken) =>
        settings.SaveAsync(engine, spokenReplies, replyVoice, aiCorrection, cleanup, recognitionModel, updatedUtc, cancellationToken);

    public Task UpdatePauseAsync(int pauseMs, CancellationToken cancellationToken) => settings.UpdatePauseAsync(pauseMs, cancellationToken);

    public Task<bool> UpdateSpokenRepliesAsync(bool spokenReplies, DateTime updatedUtc, CancellationToken cancellationToken) =>
        settings.UpdateSpokenRepliesAsync(spokenReplies, updatedUtc, cancellationToken);

    public Task<bool> UpdateReplyVoiceAsync(string replyVoice, DateTime updatedUtc, CancellationToken cancellationToken) =>
        settings.UpdateReplyVoiceAsync(replyVoice, updatedUtc, cancellationToken);
}
