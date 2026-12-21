// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Domain.Models;

public class LlmModelSyncTestResult
{
    public string ApiModelId { get; set; } = string.Empty;

    public string ModelName { get; set; } = string.Empty;

    public bool Passed { get; set; }

    public ModelTestErrorKind? ErrorKind { get; set; }

    public int DurationMs { get; set; }
}
