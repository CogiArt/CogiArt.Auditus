// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Marks an area whose controls write what Auditus takes from its own page only. Alone nothing changes. Inside a page of several apps
 * the area looks the same, but a press on a control reaches neither the control nor the server: it opens Auditus' own page at this
 * area in a window of its own, and when the owner comes back the area is asked to read again.
 * @param appOwnPageOnly - Path and fragment of the area on Auditus' own page
 * @param returned - The owner came back from that window
 */
import { DOCUMENT } from '@angular/common';
import { DestroyRef, Directive, ElementRef, inject, input, output } from '@angular/core';
import { KC_FRAME_OUTSIDE } from '@cogiart/common/frame';
import { injectOwnOrigin } from './own-origin.helper';
import { OWN_PAGE_CONTROLS, OWN_PAGE_FREE, OWN_PAGE_HELD_EVENTS, OWN_PAGE_PASSING_KEYS, OWN_PAGE_PRESS_KEYS } from './own-page-only.constants';

@Directive({ selector: '[appOwnPageOnly]' })
export class OwnPageOnlyDirective {
  readonly appOwnPageOnly = input.required<string>();
  readonly returned = output<void>();

  private readonly origin = injectOwnOrigin();
  private readonly view = inject(DOCUMENT).defaultView;
  private waiting: (() => void) | null = null;

  constructor() {
    if (inject(KC_FRAME_OUTSIDE, { optional: true }) === null) return;
    const host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
    const hold = (event: Event): void => this.hold(event);
    OWN_PAGE_HELD_EVENTS.forEach((name) => host.addEventListener(name, hold, true));
    inject(DestroyRef).onDestroy(() => {
      OWN_PAGE_HELD_EVENTS.forEach((name) => host.removeEventListener(name, hold, true));
      this.stopWaiting();
    });
  }

  private hold(event: Event): void {
    const target = event.target instanceof Element ? event.target : null;
    if (target === null || target.closest(OWN_PAGE_FREE) !== null || target.closest(OWN_PAGE_CONTROLS) === null) return;
    if (event instanceof KeyboardEvent && OWN_PAGE_PASSING_KEYS.includes(event.key)) return;
    event.preventDefault();
    event.stopImmediatePropagation();
    if (event.type === 'click' || (event instanceof KeyboardEvent && OWN_PAGE_PRESS_KEYS.includes(event.key))) this.openOwnPage();
  }

  private openOwnPage(): void {
    const view = this.view;
    if (view === null || this.origin === null) return;
    this.stopWaiting();
    const back = (): void => {
      this.stopWaiting();
      this.returned.emit();
    };
    this.waiting = () => view.removeEventListener('focus', back);
    view.addEventListener('focus', back);
    view.open(this.origin + this.appOwnPageOnly(), '_blank', 'noopener,noreferrer');
  }

  private stopWaiting(): void {
    this.waiting?.();
    this.waiting = null;
  }
}
