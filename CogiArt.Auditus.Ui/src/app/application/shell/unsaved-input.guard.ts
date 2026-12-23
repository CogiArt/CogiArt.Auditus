// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The leave guard of settings and profile: the guard of CogiArt.Common, which asks while a card holds unsaved input or a value shown
 * only once. After the session has ended nothing can be kept, so the way to the sign-in page is never asked about.
 */
import { inject } from '@angular/core';
import { CanDeactivateFn } from '@angular/router';
import { kcUnsavedInputGuard } from '@cogiart/common/frame';
import { SessionState } from '../../domain/models/session/session-state.type';
import { SessionService } from '../session/session.service';

const SESSION_ENDED: SessionState = 'SignedOut';

export const auditusUnsavedInputGuard: CanDeactivateFn<unknown> = (component, route, current, next) =>
  inject(SessionService).state() === SESSION_ENDED ? true : kcUnsavedInputGuard(component, route, current, next);
