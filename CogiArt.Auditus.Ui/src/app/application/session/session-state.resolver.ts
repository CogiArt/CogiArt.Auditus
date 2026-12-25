// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Asks the API for the session state before an open page that shows something else after the sign-in was handed over to another app.
 * A resolver and not a guard: it never keeps the page from opening.
 */
import { inject } from '@angular/core';
import { ResolveFn } from '@angular/router';
import { SessionState } from '../../domain/models/session/session-state.type';
import { SessionService } from './session.service';

export const sessionStateResolver: ResolveFn<SessionState | null> = () => inject(SessionService).refresh();
