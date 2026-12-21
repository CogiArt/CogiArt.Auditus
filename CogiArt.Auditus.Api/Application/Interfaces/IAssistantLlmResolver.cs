// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Assistant;

namespace CogiArt.Auditus.Api.Application.Interfaces;

/// <summary>
/// The one door to the model of the assistant: the default model with its pseudonymisation session, or null when no usable default
/// model is configured.
/// </summary>
public interface IAssistantLlmResolver
{
    Task<AssistantLlm?> ResolveAsync(CancellationToken cancellationToken);
}
