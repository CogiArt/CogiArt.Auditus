// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The leave guard of settings and profile: the guard of CogiArt.Common, which asks while a card holds unsaved input or a value shown
 * only once. What the shell holds beside the page stays and is not asked about (PageLeaveCheckService). After the session has ended
 * nothing can be kept, so the way to the sign-in page is never asked about.
 */
import { inject } from '@angular/core';
import { CanDeactivateFn } from '@angular/router';
import { kcUnsavedInputGuard } from '@cogiart/common/frame';
import { SessionState } from '../../domain/models/session/session-state.type';
import { SessionService } from '../session/session.service';
import { PageLeaveCheckService } from './page-leave-check.service';

const SESSION_ENDED: SessionState = 'SignedOut';

export const auditusUnsavedInputGuard: CanDeactivateFn<unknown> = (component, route, current, next) => {
  if (inject(SessionService).state() === SESSION_ENDED) return true;
  return inject(PageLeaveCheckService).during(() => kcUnsavedInputGuard(component, route, current, next));
};
