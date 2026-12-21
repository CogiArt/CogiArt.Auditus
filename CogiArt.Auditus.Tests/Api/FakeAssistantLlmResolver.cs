// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Assistant;
using CogiArt.Auditus.Api.Application.Interfaces;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The assistant's model door for an API test: it gives the model a test set, or none.
/// </summary>
internal sealed class FakeAssistantLlmResolver : IAssistantLlmResolver
{
    internal AssistantLlm? Llm { get; set; }

    public Task<AssistantLlm?> ResolveAsync(CancellationToken cancellationToken) => Task.FromResult(Llm);
}
