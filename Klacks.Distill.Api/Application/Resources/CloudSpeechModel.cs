// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// One recognition model of a cloud provider.
/// </summary>
/// <param name="Id">The id of the choice, as it is stored</param>
/// <param name="ProviderId">The stored provider whose address and key are used</param>
/// <param name="ApiModelId">The id of the model at the provider</param>
/// <param name="LanguageField">The form field the provider takes the language in</param>
public sealed record CloudSpeechModel(string Id, string ProviderId, string ApiModelId, string LanguageField);
