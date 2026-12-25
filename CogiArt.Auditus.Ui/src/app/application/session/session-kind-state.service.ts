// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What kind of session this page runs in, as the session answer says it; SessionService writes it. It has no dependencies, so the
 * places that only word a refusal can read it.
 * @param emergencyLinkSession - True for a session opened with an emergency link
 * @param houseSession - True for a session that came from a sign-in at another app
 */
import { Injectable, signal } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class SessionKindStateService {
  readonly emergencyLinkSession = signal(false);
  readonly houseSession = signal(false);
}
