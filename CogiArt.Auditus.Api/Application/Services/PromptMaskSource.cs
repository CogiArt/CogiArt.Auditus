// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services.Assistant.Pseudonymization;

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>
/// Decides in one place how a message of the mail processing is masked, by the same rule as the assistant: a model that is not local
/// always gets codes, nobody can switch that off, and only a local model gets the message as it is. The names are those Auditus knows
/// plus the sender and the people of the chat context of this very message. When the names cannot be read nothing is sent.
/// </summary>
/// <param name="dictionaries">Builds the names, addresses and hosts that are masked</param>
public sealed class PromptMaskSource(IPseudonymDictionarySource dictionaries)
{
    internal async Task<PromptMask> ForAsync(ConfiguredLlm llm, SourceMessage message, CancellationToken cancellationToken)
    {
        if (LocalModelEndpoint.IsLocal(llm.LocalCandidateBaseUrl, llm.ApiModelId))
        {
            return PromptMask.None;
        }

        var names = (message.Context ?? []).Select(line => line.SenderName).Prepend(message.SenderName).ToList();
        return PromptMask.Of(await dictionaries.BuildAsync(names, [message.SenderAddress], cancellationToken));
    }
}
