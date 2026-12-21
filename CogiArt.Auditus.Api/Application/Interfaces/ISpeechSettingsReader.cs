// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Settings;

namespace CogiArt.Auditus.Api.Application.Interfaces;

/// <summary>
/// Reads the speech settings that apply now (the stored row or the defaults); it cannot write.
/// </summary>
public interface ISpeechSettingsReader
{
    Task<EffectiveSpeechSettings> GetAsync(CancellationToken cancellationToken);
}
