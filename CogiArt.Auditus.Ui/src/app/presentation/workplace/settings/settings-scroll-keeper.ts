// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Keeps the target of a fragment link in view while the cards above it load: it realigns on every change of the content's size
 * until the owner does something (wheel, finger, key, pointer) or the time is up. It needs no card to report that it is loaded.
 * @param content - The element whose size changes are followed
 * @param realign - Scrolls the target back into its place
 */
const OWNER_EVENTS = ['wheel', 'touchstart', 'keydown', 'pointerdown'] as const;
const LISTENER_OPTIONS = { capture: true, passive: true } as const;
const KEEP_MS = 10000;

export class SettingsScrollKeeper {
  private observer: ResizeObserver | null = null;
  private timer: ReturnType<typeof setTimeout> | null = null;
  private readonly onOwnerEvent = (): void => this.stop();

  constructor(
    private readonly content: HTMLElement,
    private readonly realign: () => void,
  ) {}

  start(): void {
    if (typeof ResizeObserver === 'undefined') return;
    this.observer = new ResizeObserver(() => this.realign());
    this.observer.observe(this.content);
    OWNER_EVENTS.forEach((name) => this.content.ownerDocument.addEventListener(name, this.onOwnerEvent, LISTENER_OPTIONS));
    this.timer = setTimeout(() => this.stop(), KEEP_MS);
  }

  stop(): void {
    this.observer?.disconnect();
    this.observer = null;
    if (this.timer !== null) clearTimeout(this.timer);
    this.timer = null;
    OWNER_EVENTS.forEach((name) => this.content.ownerDocument.removeEventListener(name, this.onOwnerEvent, LISTENER_OPTIONS));
  }
}
