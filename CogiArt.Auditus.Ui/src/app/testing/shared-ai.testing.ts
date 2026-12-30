// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';

export const SHARED_AI_URL = '/api/llm/shared';

/** Answers every open question for the choice of the AI with "own providers"; does nothing when nobody asked. */
export function answerOwnAi(http: HttpTestingController): void {
  for (const request of http.match(SHARED_AI_URL).filter((asked) => !asked.cancelled)) request.flush({ paired: false, locked: false, connectedApps: false, choice: null, voiceAtHouse: false });
}
