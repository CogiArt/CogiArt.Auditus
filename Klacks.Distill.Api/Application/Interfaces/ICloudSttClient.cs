// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Has a recording turned into text by the cloud provider whose key the owner stored.
/// </summary>
public interface ICloudSttClient
{
    /// <param name="provider">The stored provider</param>
    /// <param name="model">The recognition model of the provider</param>
    /// <param name="wav">The recording</param>
    /// <param name="language">The spoken language, a two-letter code</param>
    Task<SpeechTranscriptionResult> TranscribeAsync(
        LlmProviderSetting provider, CloudSpeechModel model, byte[] wav, string language, CancellationToken cancellationToken);
}
