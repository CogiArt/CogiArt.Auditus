// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Domain.Services.Assistant.Providers;

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>
/// Decides with a single tool-less LLM call, from platform, sender and subject only, whether a message recognised as bulk
/// deserves the full distillation. It never sees the body, makes one call without a retry, and never throws for a failed call: an
/// answer that is not a clean verdict is reported as no verdict, and a failed call is followed by one probe of the provider (as in
/// the distiller) to tell a provider that cannot be used from a call that failed for another reason. A reference that may not reach a
/// model (<see cref="AiExclusionGuard"/>) is refused with <see cref="Domain.Exceptions.AiExcludedMessageException"/> before any
/// provider call; that is the one exception it throws on purpose.
/// </summary>
/// <param name="masks">Masks the sender and the subject for a model that is not local</param>
public sealed class BulkRelevanceChecker(PromptMaskSource masks) : IBulkRelevanceChecker
{
    public async Task<BulkCheckOutcome> CheckAsync(
        ConfiguredLlm llm, SourceAccount account, MessageRef messageRef, SourceMessage message, CancellationToken cancellationToken)
    {
        AiExclusionGuard.EnsureAllowed(account, messageRef);
        var request = BuildRequest(message, llm.ApiModelId, await masks.ForAsync(llm, message, cancellationToken));
        LLMProviderResponse response;
        try
        {
            response = await llm.Provider.ProcessAsync(request, cancellationToken);
        }
        catch (Exception exception) when (LlmCallGuard.IsTransportFailure(exception, cancellationToken))
        {
            return await FailureOutcomeAsync(llm, 0, 0, cancellationToken);
        }

        var inputTokens = TokenCount.Sum(response.Usage.InputTokens);
        var outputTokens = TokenCount.Sum(response.Usage.OutputTokens, response.ReasoningTokens);
        if (!response.Success)
        {
            return await FailureOutcomeAsync(llm, inputTokens, outputTokens, cancellationToken);
        }

        bool? verdict = BulkRelevanceParser.TryParse(response.Content, out var deservesFullLook) ? deservesFullLook : null;
        return new BulkCheckOutcome(verdict, inputTokens, outputTokens);
    }

    private static async Task<BulkCheckOutcome> FailureOutcomeAsync(
        ConfiguredLlm llm, int inputTokens, int outputTokens, CancellationToken cancellationToken)
    {
        var providerWorks = await LlmCallGuard.ProviderWorksAsync(llm, cancellationToken);
        return new BulkCheckOutcome(null, inputTokens, outputTokens, ProviderUnavailable: !providerWorks);
    }

    private static LLMProviderRequest BuildRequest(SourceMessage message, string apiModelId, PromptMask mask) => mask.Checked(new()
    {
        SystemPrompt = mask.SystemText(BulkRelevancePrompt.SystemText),
        Message = BulkRelevancePrompt.UserText(message, mask),
        ModelId = apiModelId,
        Temperature = BulkCheckDefaults.Temperature,
        MaxTokens = BulkCheckDefaults.MaxOutputTokens,
        ThinkingBudgetTokens = ThinkingBudgetConstants.Disabled,
    });
}
