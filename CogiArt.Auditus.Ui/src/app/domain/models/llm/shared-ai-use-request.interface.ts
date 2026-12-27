// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface SharedAiUseRequest {
  readonly providerId: string;
  readonly address: string;
  readonly modelId: string;
  readonly apiModelId: string;
}
