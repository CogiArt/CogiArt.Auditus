// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** How long a message of the thread is kept, in days; null while the API does not know. */
export interface AssistantRetention {
  readonly days: number | null;
}
