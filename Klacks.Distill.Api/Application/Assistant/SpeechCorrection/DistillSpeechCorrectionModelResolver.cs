// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Speech.Correction;
using Klacks.Distill.Api.Application.Interfaces;

namespace Klacks.Distill.Api.Application.Assistant.SpeechCorrection;

/// <summary>
/// Distill's correction model for the speech area of the Klacks.Common library: the owner's default model through the one door of the
/// assistant (<see cref="IAssistantLlmResolver"/>), so the AI correction is masked exactly like the assistant: a model that is not local
/// gets the restoring provider and a fresh masking session, a local one the plain provider. No usable default model gives null (the
/// library then skips the correction). The library's own resolvers must never answer in Distill, because they send the text unmasked;
/// <c>RequireAppCorrectionResolver</c> stops the start when this registration is missing.
/// </summary>
/// <param name="resolver">Gives the default model with its masking session</param>
public sealed class DistillSpeechCorrectionModelResolver(IAssistantLlmResolver resolver) : ISpeechCorrectionModelResolver
{
    public async Task<ISpeechCorrectionModel?> ResolveAsync(CancellationToken cancellationToken) =>
        await resolver.ResolveAsync(cancellationToken) is { } llm ? new PseudonymizedSpeechCorrectionModel(llm) : null;
}
