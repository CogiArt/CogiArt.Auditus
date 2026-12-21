// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Common.Api.Speech.Correction;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Domain.Services.Assistant.Providers;
using CogiArt.Auditus.Api.Domain.Services.Assistant.Pseudonymization;

namespace CogiArt.Auditus.Api.Application.Assistant.SpeechCorrection;

/// <summary>
/// One model of the AI correction, wrapped in the masking session of the call: the text is masked by the session
/// (<see cref="IPseudonymSession.PseudonymizeText"/>), a term goes along only when the session would not mask it, and an answer that
/// still holds a pseudonym token after the provider restored it is not used. The call has the model's thinking switched off, no
/// streaming, and the temperature and the most output tokens of the library's request. The answer's content comes back restored by the
/// provider the resolver gave (the restoring decorator for a model that is not local).
/// </summary>
/// <param name="llm">The model, its provider and its masking session</param>
public sealed partial class PseudonymizedSpeechCorrectionModel(AssistantLlm llm) : ISpeechCorrectionModel
{
    private const string TokenPattern =
        PseudonymTokenShape.BoundaryBefore + "(?:" + PseudonymTokenShape.PrefixAlternation + ")-" + PseudonymTokenShape.DigitsPattern;

    public string ModelId => llm.ApiModelId;

    public bool MasksText => llm.Session.IsActive;

    public string Mask(string text) => llm.Session.PseudonymizeText(text);

    public bool MayCarry(string term) => !llm.Session.ContainsUnmaskedValue(term);

    public bool HasLeftover(string answer) => LeftoverToken().IsMatch(answer);

    public async Task<SpeechCorrectionAnswer> CompleteAsync(SpeechCorrectionRequest request, CancellationToken cancellationToken)
    {
        var response = await llm.Provider.ProcessAsync(
            new LLMProviderRequest
            {
                ModelId = llm.ApiModelId,
                SystemPrompt = request.SystemText,
                Message = request.Message,
                Temperature = request.Temperature,
                MaxTokens = request.MaxOutputTokens,
                ThinkingBudgetTokens = ThinkingBudgetConstants.Disabled,
                Stream = false,
            },
            cancellationToken);
        var usage = response.Usage;
        var reported = usage.TotalTokens > 0;
        return new SpeechCorrectionAnswer(
            response.Success,
            response.Content,
            response.OutputTruncated,
            response.ReasoningWithoutContent,
            reported ? TokenCount.Sum(usage.InputTokens, usage.CacheCreationInputTokens, usage.CacheReadInputTokens) : 0,
            reported ? TokenCount.Sum(usage.OutputTokens, response.ReasoningTokens) : 0);
    }

    [GeneratedRegex(TokenPattern, RegexOptions.CultureInvariant)]
    private static partial Regex LeftoverToken();
}
