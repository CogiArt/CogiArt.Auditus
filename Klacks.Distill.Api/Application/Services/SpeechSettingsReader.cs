// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Speech.Settings;
using Klacks.Distill.Api.Application.Interfaces;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Reads the speech settings that apply now, read-only for the assistant: the stored row of the Klacks.Common library's speech area,
/// or the defaults of its <see cref="LocalSpeechTarget"/>.
/// </summary>
/// <param name="repository">Reads the single speech settings row</param>
/// <param name="target">Supplies the defaults</param>
public sealed class SpeechSettingsReader(ISpeechSettingsRepository repository, LocalSpeechTarget target) : ISpeechSettingsReader
{
    public async Task<EffectiveSpeechSettings> GetAsync(CancellationToken cancellationToken) =>
        target.Resolve(await repository.FindAsync(cancellationToken));
}
