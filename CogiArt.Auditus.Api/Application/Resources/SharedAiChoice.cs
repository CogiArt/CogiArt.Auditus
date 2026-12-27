// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Application.Resources;

public sealed record SharedAiChoice(
    string ProviderId, string ProviderName, string Address, string ModelId, string ModelName, string ApiModelId, SharedAiPause Pause);
