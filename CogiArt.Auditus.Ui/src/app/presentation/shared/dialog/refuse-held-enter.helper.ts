// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A closed dialog gives the focus back to the element that opened it, and the Enter that confirmed the dialog may still be held:
 * its repeats must not open the dialog again. The listener stays on that element; the browser keeps one per element.
 * @param element - What had the focus when the dialog opened; nothing happens without one and in a field that takes line breaks
 */
const ENTER_KEY = 'Enter';
const LINE_BREAKERS = 'textarea, [contenteditable]';

const refuseRepeat = (event: Event): void => {
  const key = event as KeyboardEvent;
  if (key.repeat && key.key === ENTER_KEY) event.preventDefault();
};

export function refuseHeldEnter(element: Element | null): void {
  if (element === null || element === element.ownerDocument.body || element.matches(LINE_BREAKERS)) return;
  element.addEventListener('keydown', refuseRepeat, true);
}
