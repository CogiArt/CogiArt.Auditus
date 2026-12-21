// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Enums;

public enum UpdateLlmProviderResult
{
    Updated = 0,
    UnknownProvider = 1,
    InvalidBaseUrl = 2,
    InvalidProviderName = 3,
}
