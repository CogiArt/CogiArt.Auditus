// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tells whether the router is just asking about leaving a page. What the shell holds beside the router outlet stays through such a
 * navigation, so its reports of unsaved input do not count then; a full reload of the window would lose it, so they count otherwise.
 * @param leaving - True while the check of during() runs
 */
import { Injectable, signal } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class PageLeaveCheckService {
  private readonly checking = signal(false);
  readonly leaving = this.checking.asReadonly();

  during<T>(check: () => T): T {
    this.checking.set(true);
    try {
      return check();
    } finally {
      this.checking.set(false);
    }
  }
}
