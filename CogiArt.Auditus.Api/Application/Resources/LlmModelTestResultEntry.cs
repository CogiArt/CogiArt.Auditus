// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Application.Resources;

public sealed record LlmModelTestResultEntry(string ApiModelId, string ModelName, bool Passed, ModelTestErrorKind? ErrorKind, int DurationMs);
