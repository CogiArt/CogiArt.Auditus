// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Says whether a page holds something the owner would lose by leaving it: a one-time code that is shown once (the connect code of
 * another app, the pairing code of the browser extension) or recovery codes not yet confirmed as kept. A part that shows such a
 * thing registers a question with watch for as long as it lives; the leave guard of the CogiArt.Common library and the jumps of the
 * client shell ask hasUnsaved (KC_SECTIONS_CONFIG). After the session has ended nothing is held, so the way to the sign-in page is
 * never asked about.
 * @param holds - True while leaving would lose something
 * @param destroyRef - The part's lifetime; the question ends with it
 */
import { DestroyRef, inject, Injectable } from '@angular/core';
import { SessionState } from '../../domain/models/session/session-state.type';
import { SessionService } from '../session/session.service';

const SESSION_ENDED: SessionState = 'SignedOut';

@Injectable({ providedIn: 'root' })
export class UnsavedInputService {
  private readonly session = inject(SessionService);
  private readonly watched = new Set<() => boolean>();

  watch(holds: () => boolean, destroyRef: DestroyRef): void {
    this.watched.add(holds);
    destroyRef.onDestroy(() => this.watched.delete(holds));
  }

  hasUnsaved(): boolean {
    return this.session.state() !== SESSION_ENDED && [...this.watched].some((holds) => holds());
  }
}
