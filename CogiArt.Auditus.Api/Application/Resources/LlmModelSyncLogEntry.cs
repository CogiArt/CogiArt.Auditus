// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Application.Resources;

public sealed record LlmModelSyncLogEntry(
    Guid Id,
    string ProviderId,
    string ProviderName,
    DateTime SyncedAt,
    int NewModelsCount,
    int FailedModelsCount,
    int DeactivatedModelsCount,
    List<string> NewModelNames,
    List<string> FailedModelNames,
    List<string> DeactivatedModelNames,
    List<LlmModelTestResultEntry> ModelTestResults);
